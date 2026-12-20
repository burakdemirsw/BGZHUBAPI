using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Operations;
using Wms.Application.DTOs.Stock;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;
using WmsOrderStatus = Wms.Domain.Enums.WmsOrderStatus;

namespace Wms.Persistance.Concretes.Services.Operations
{
    /// <summary>
    /// <see cref="IWmsPackingService"/> implementasyonu (Raf Takip'teki paketleme masası). Okutulan ürün emirdeki siparişlerden ona
    /// ihtiyacı olana yazılır (WmsPickingInvoiceLines: emir + sipariş + barkod); masada açık sipariş varsa ona, yoksa paketlenmesine
    /// başlanmış siparişe, yoksa en az ürünü kalan siparişe. Ekran siparişin emirdeki gözünü (<c>Slot</c>) büyük gösterir: ayrıştırma
    /// rafında aynı numaralı göz kullanılır.
    /// </summary>
    /// <remarks>
    /// Siparişin bu emirde toplanan bütün ürünleri okutulunca sipariş "paketlendi" olur ve ürünleri depo stoğundan düşer (sipariş
    /// sevki, raf belirtilmez: toplanan ürün raftan sepete alınmıştı). Eksiği olan sipariş (bütün ürünleri toplanmamış) paketlenemez.
    /// Fatura, kargo etiketi ve kanala "paketlendi" bildirimi sonraki adımdır.
    /// </remarks>
    internal sealed class WmsPackingService : IWmsPackingService
    {
        private const int MaxScanQuantity = 1_000;

        private readonly WmsDbContext _context;
        private readonly WmsOperationLookup _lookup;
        private readonly IWmsStockService _stockService;

        public WmsPackingService(WmsDbContext context, WmsOperationLookup lookup, IWmsStockService stockService)
        {
            _context = context;
            _lookup = lookup;
            _stockService = stockService;
        }

        /// <inheritdoc />
        public async Task<WmsPackingSession> OpenAsync(WmsPackingOpenRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var value = WmsOperationLookup.Clean(request.PickingOrBasket, 100)
                        ?? throw WmsErrors.OperationInvalidRequest("Emir numarası ya da sepet okutulmalıdır.");

            var pickings = _context.Set<WmsPicking>().AsNoTracking().Where(p => p.CompanyId == request.CompanyId);
            var picking = await pickings.FirstOrDefaultAsync(p => p.PickingNumber == value, cancellationToken);
            if (picking is null)
            {
                // Sepet: o sepetle toplanmış en son emir
                var basketCodes = _context.Set<WmsPickingBasket>().AsNoTracking()
                    .Where(b => b.CompanyId == request.CompanyId && (b.BasketCode == value || b.BasketBarcode == value))
                    .Select(b => b.BasketCode);
                var pickingIds = _context.Set<WmsPickingLine>().AsNoTracking()
                    .Where(l => l.CompanyId == request.CompanyId && l.BasketCode != null && basketCodes.Contains(l.BasketCode))
                    .Select(l => l.PickingId);
                picking = await pickings
                    .Where(p => pickingIds.Contains(p.Id) && p.Status != (byte)WmsPickingStatus.Cancelled)
                    .OrderByDescending(p => p.CompletedDate ?? p.CreatedDate)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            if (picking is null || picking.Status == (byte)WmsPickingStatus.Cancelled)
                throw WmsErrors.PickingNotFound;
            EnsurePackable(picking);
            return await BuildSessionAsync(picking, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsPackScanResult> ScanAsync(WmsPackScanRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Quantity is <= 0 or > MaxScanQuantity)
                throw WmsErrors.OperationInvalidRequest($"Adet 1 ile {MaxScanQuantity} arasında olmalıdır.");

            var scanned = await _lookup.ResolveBarcodeAsync(request.CompanyId, request.Barcode, cancellationToken);
            var key = scanned.Key;
            var quantity = checked(request.Quantity * scanned.Multiplier);

            var (orderId, isCompleted) = await _lookup.InTransactionAsync<(Guid OrderId, bool IsCompleted)>(async ct =>
            {
                var picking = await _context.Set<WmsPicking>().AsNoTracking()
                                  .FirstOrDefaultAsync(p => p.Id == request.PickingId && p.CompanyId == request.CompanyId, ct)
                              ?? throw WmsErrors.PickingNotFound;
                EnsurePackable(picking);

                var state = await LoadStateAsync(picking, ct);
                var candidates = state.Orders
                    .Where(o => !o.IsPacked && o.Need(key) > 0)
                    .ToList();
                if (candidates.Count == 0)
                    throw WmsErrors.PackingItemNotNeeded(key.Label);

                var packable = candidates.Where(o => o.IsPackable).ToList();
                if (packable.Count == 0)
                    throw WmsErrors.OperationInvalidRequest(
                        $"{key.Label} eksikli siparişe ait ({string.Join(", ", candidates.Select(o => o.OrderNumber).Take(5))}); eksik toplanınca paketlenir.");

                var order = packable.FirstOrDefault(o => o.OrderId == request.OrderId)
                            ?? packable.OrderByDescending(o => o.PackedTotal > 0)
                                .ThenBy(o => o.RemainingTotal)
                                .ThenBy(o => o.Slot)
                                .First();
                if (quantity > order.Need(key))
                    throw WmsErrors.OperationInvalidRequest($"{order.OrderNumber} siparişine {key.Label} için en çok {order.Need(key)} adet okutulur.");

                var now = DateTime.UtcNow;
                _context.Add(new WmsPickingInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    PickingNumber = picking.PickingNumber,
                    OrderNumber = order.OrderNumber,
                    Barcode = scanned.Barcode,
                    ItemCode = key.ItemCode,
                    ColorCode = key.ColorCode,
                    ItemDim1Code = key.ItemDim1Code,
                    Quantity = quantity,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                });
                order.Packed[key] = order.Packed.GetValueOrDefault(key) + quantity;

                if (order.RemainingTotal > 0)
                    return (order.OrderId, false);

                // Sipariş tamamlandı: paketlendi + depo stoğundan düşer (sevk)
                var entity = await _context.Set<WmsOrder>().FirstAsync(o => o.Id == order.OrderId, ct);
                entity.StatusCode = (byte)WmsOrderStatus.Packed;
                entity.StatusDate = now;
                entity.LastUpdatedUserId = userId;
                entity.UpdatedDate = now;
                var service = (byte)WmsItemTypeCode.Service;
                var orderLines = await _context.Set<WmsOrderLine>()
                    .Where(l => l.OrderHeaderId == order.OrderId && (l.ItemTypeCode == null || l.ItemTypeCode != service))
                    .ToListAsync(ct);
                foreach (var line in orderLines.Where(l => l.StatusCode < (byte)WmsOrderStatus.Packed))
                {
                    line.StatusCode = (byte)WmsOrderStatus.Packed;
                    line.LastUpdatedUserId = userId;
                    line.UpdatedDate = now;
                }
                await _context.SaveChangesAsync(ct);

                await _stockService.PostAsync(
                    new WmsStockPostRequest(request.CompanyId, WmsStockProcessCodes.OrderShipment, WmsApplicationCodes.Order, order.OrderId,
                        order.Packed.Where(p => p.Value > 0)
                            .Select(p => new WmsStockPostLine(WmsStockTransType.Out, picking.WarehouseCode, p.Key.ItemCode, p.Value)
                            {
                                ColorCode = p.Key.ColorCode,
                                ItemDim1Code = p.Key.ItemDim1Code
                            })
                            .ToList())
                    {
                        DocumentNumber = order.OrderNumber,
                        CurrAccTypeCode = entity.CurrAccTypeCode,
                        CurrAccCode = entity.CurrAccCode
                    },
                    userId, ct);
                return (order.OrderId, true);
            }, cancellationToken);

            var picking = await _context.Set<WmsPicking>().AsNoTracking().FirstAsync(p => p.Id == request.PickingId, cancellationToken);
            var session = await BuildSessionAsync(picking, cancellationToken);
            var packed = session.Orders.First(o => o.OrderId == orderId);
            var item = (await _lookup.DescribeAsync(request.CompanyId, [key], cancellationToken))[key];
            return new WmsPackScanResult(item, packed.OrderId, packed.OrderNumber, packed.Slot, isCompleted, session);
        }

        private static void EnsurePackable(WmsPicking picking)
        {
            if (picking.Status is not ((byte)WmsPickingStatus.Done or (byte)WmsPickingStatus.Partial))
                throw WmsErrors.PackingNotReady;
        }

        private async Task<WmsPackingSession> BuildSessionAsync(WmsPicking picking, CancellationToken ct)
        {
            var state = await LoadStateAsync(picking, ct);
            var keys = state.Orders.SelectMany(o => o.Required.Keys.Concat(o.Picked.Keys)).Distinct().ToList();
            var items = await _lookup.DescribeAsync(picking.CompanyId, keys, ct);
            var names = await _lookup.GetCurrAccNamesAsync(picking.CompanyId, state.Orders.Select(o => (o.CurrAccTypeCode, o.CurrAccCode)), ct);

            var orders = state.Orders
                .OrderBy(o => o.Slot)
                .Select(o => new WmsPackingOrder(o.OrderId, o.OrderNumber, o.Slot, o.SalesChannel, names.GetValueOrDefault((o.CurrAccTypeCode, o.CurrAccCode)),
                    o.IsPacked, o.IsPackable,
                    o.Picked.Keys.Union(o.Required.Keys)
                        .OrderBy(k => k.ItemCode, StringComparer.Ordinal).ThenBy(k => k.ColorCode).ThenBy(k => k.ItemDim1Code)
                        .Select(k => new WmsPackingLine(items[k], o.Required.GetValueOrDefault(k), o.Picked.GetValueOrDefault(k), o.Packed.GetValueOrDefault(k)))
                        .ToList()))
                .ToList();
            return new WmsPackingSession(picking.Id, picking.PickingNumber, (WmsPickingStatus)picking.Status, orders);
        }

        /// <summary>Emirdeki siparişlerin istenen / bu emirde toplanan / paketlenen adetleri.</summary>
        private async Task<PackingState> LoadStateAsync(WmsPicking picking, CancellationToken ct)
        {
            var pickingLines = await _context.Set<WmsPickingLine>().AsNoTracking()
                .Where(l => l.PickingId == picking.Id && l.OrderHeaderId != null)
                .Select(l => new { OrderId = l.OrderHeaderId!.Value, l.ItemCode, l.ColorCode, l.ItemDim1Code, l.PickedQuantity })
                .ToListAsync(ct);
            var orderIds = pickingLines.Select(l => l.OrderId).Distinct().ToList();
            var orders = await _context.Set<WmsOrder>().AsNoTracking()
                .Where(o => orderIds.Contains(o.Id))
                .Select(o => new { o.Id, o.OrderNumber, o.SalesChannel, o.CurrAccTypeCode, o.CurrAccCode, o.StatusCode })
                .ToListAsync(ct);
            var service = (byte)WmsItemTypeCode.Service;
            var orderLines = await _context.Set<WmsOrderLine>().AsNoTracking()
                .Where(l => orderIds.Contains(l.OrderHeaderId) && l.ItemCode != null && (l.ItemTypeCode == null || l.ItemTypeCode != service))
                .Select(l => new { l.OrderHeaderId, l.ItemCode, l.ColorCode, l.ItemDim1Code, l.Quantity, l.CancelQuantity, l.PickedQuantity })
                .ToListAsync(ct);
            var packedRows = await _context.Set<WmsPickingInvoiceLine>().AsNoTracking()
                .Where(l => l.CompanyId == picking.CompanyId && l.PickingNumber == picking.PickingNumber)
                .GroupBy(l => new { l.OrderNumber, l.ItemCode, l.ColorCode, l.ItemDim1Code })
                .Select(g => new { g.Key.OrderNumber, g.Key.ItemCode, g.Key.ColorCode, g.Key.ItemDim1Code, Quantity = g.Sum(l => l.Quantity) })
                .ToListAsync(ct);

            var slots = WmsPickingOperationService.Slots(orders.ToDictionary(o => o.Id, o => o.OrderNumber));
            var result = new List<PackingOrderState>();
            foreach (var order in orders)
            {
                var own = orderLines.Where(l => l.OrderHeaderId == order.Id).ToList();
                var state = new PackingOrderState(order.Id, order.OrderNumber, slots[order.Id], order.SalesChannel, order.CurrAccTypeCode, order.CurrAccCode,
                    // Paketlendi ve sonrası (kargoda, teslim) kapanmıştır; iptal / iade de paketlenmez.
                    IsPacked: order.StatusCode is (byte)WmsOrderStatus.Packed or (byte)WmsOrderStatus.Shipped or (byte)WmsOrderStatus.Delivered
                        or (byte)WmsOrderStatus.Cancelled or (byte)WmsOrderStatus.Returned,
                    IsPackable: own.All(l => l.Quantity - l.CancelQuantity - l.PickedQuantity <= 0));
                foreach (var line in own)
                    Add(state.Required, new WmsItemKey(line.ItemCode!, line.ColorCode, line.ItemDim1Code), line.Quantity - line.CancelQuantity);
                foreach (var line in pickingLines.Where(l => l.OrderId == order.Id))
                    Add(state.Picked, new WmsItemKey(line.ItemCode, line.ColorCode, line.ItemDim1Code), line.PickedQuantity);
                foreach (var line in packedRows.Where(l => l.OrderNumber == order.OrderNumber))
                    Add(state.Packed, new WmsItemKey(line.ItemCode, line.ColorCode, line.ItemDim1Code), line.Quantity);
                result.Add(state);
            }

            return new PackingState(result);
        }

        private static void Add(Dictionary<WmsItemKey, int> map, WmsItemKey key, int quantity)
            => map[key] = map.GetValueOrDefault(key) + quantity;

        private sealed record PackingState(List<PackingOrderState> Orders);

        private sealed record PackingOrderState(Guid OrderId, string OrderNumber, int Slot, string? SalesChannel, byte CurrAccTypeCode,
            string CurrAccCode, bool IsPacked, bool IsPackable)
        {
            public Dictionary<WmsItemKey, int> Required { get; } = [];

            /// <summary>Bu emirde toplanan (paketlenecek olan).</summary>
            public Dictionary<WmsItemKey, int> Picked { get; } = [];

            public Dictionary<WmsItemKey, int> Packed { get; } = [];

            public int Need(WmsItemKey key) => Picked.GetValueOrDefault(key) - Packed.GetValueOrDefault(key);

            public int PackedTotal => Packed.Values.Sum();

            public int RemainingTotal => Picked.Sum(p => Math.Max(p.Value - Packed.GetValueOrDefault(p.Key), 0));
        }
    }
}
