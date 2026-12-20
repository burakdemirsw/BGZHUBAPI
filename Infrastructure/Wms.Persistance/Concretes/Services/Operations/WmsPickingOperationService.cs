using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// <see cref="IWmsPickingOperationService"/> implementasyonu (Raf Takip'teki paket / toplama akışının karşılığı).
    /// </summary>
    /// <remarks>
    /// <para>Toplanabilir sipariş: emrin deposunda, iptal edilmemiş, durumu yeni / onaylandı / toplanıyor; toplanmamış ürün satırı
    /// var (hizmet satırı sayılmaz) ve açık bir emirde değil. Stok kesin ayrılmaz (Raf Takip gibi): toplanabilir adet = raf stoğu −
    /// açık emirlerde o raftan toplanmayı bekleyen adet. Liste acil sipariş (anlaşılan teslim tarihi) önce gelecek biçimde stoğu
    /// sırayla dağıtır.</para>
    /// <para>Emir açılırken siparişler önce "toplanıyor" yapılıp kaydedilir: satır kilidi aynı siparişle aynı anda açılan ikinci
    /// emri bekletir, o da siparişi açık emirde bulup reddeder. Satırlar toplama rotasına (rafın PickSequence'ı) göre raflara
    /// bölünür.</para>
    /// <para>Toplanan ürün raftan sepete stok motoruyla taşınır (raf stoğu düşer, depo stoğu paketlemede düşer); sipariş
    /// satırının toplanan adedi artar. Bütün ürünleri toplanan sipariş emir bitince "toplandı" olur; eksiği kalan sipariş
    /// "toplanıyor"da kalır ve kalan adediyle yeniden toplanabilir listesine düşer.</para>
    /// </remarks>
    internal sealed class WmsPickingOperationService : IWmsPickingOperationService
    {
        private const string PickingTypeCode = "ORDER_PICK";
        private const string SequenceCode = "Picking";
        private const int MaxOrdersPerPicking = 500;
        private const int MaxCandidates = 5000;
        private const int MaxList = 500;
        private const int MaxScanQuantity = 10_000;

        private static readonly byte[] PickableOrderStatuses =
            [(byte)WmsOrderStatus.New, (byte)WmsOrderStatus.Approved, (byte)WmsOrderStatus.Picking];

        private static readonly byte[] ClosedPickingStatuses =
            [(byte)WmsPickingStatus.Done, (byte)WmsPickingStatus.Partial, (byte)WmsPickingStatus.Cancelled];

        private readonly WmsDbContext _context;
        private readonly WmsOperationLookup _lookup;
        private readonly IWmsStockService _stockService;
        private readonly IWmsCodeSequenceService _codeSequenceService;

        public WmsPickingOperationService(WmsDbContext context, WmsOperationLookup lookup, IWmsStockService stockService,
            IWmsCodeSequenceService codeSequenceService)
        {
            _context = context;
            _lookup = lookup;
            _stockService = stockService;
            _codeSequenceService = codeSequenceService;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TOPLANACAK SİPARİŞLER
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsPickableOrdersResponse> GetPickableOrdersAsync(WmsPickableOrdersRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            var candidates = await LoadCandidatesAsync(request.CompanyId, warehouse.WarehouseCode, null, cancellationToken);
            var channels = candidates.Select(c => c.SalesChannel).OfType<string>().Distinct().OrderBy(c => c, StringComparer.CurrentCulture).ToList();

            var channel = WmsOperationLookup.Clean(request.SalesChannel, 50);
            if (channel is not null)
                candidates = candidates.Where(c => c.SalesChannel == channel).ToList();

            await AllocateAsync(request.CompanyId, warehouse.WarehouseCode, candidates, cancellationToken);
            var names = await _lookup.GetCurrAccNamesAsync(request.CompanyId, candidates.Select(c => (c.CurrAccTypeCode, c.CurrAccCode)), cancellationToken);

            var orders = candidates
                .Select(c => new WmsPickableOrder(c.OrderId, c.OrderNumber, c.OrderDate, c.SalesChannel,
                    names.GetValueOrDefault((c.CurrAccTypeCode, c.CurrAccCode)), c.AgreedDeliveryDate,
                    c.Lines.Count, c.Lines.Sum(l => l.Open), c.Reason is null, c.Reason))
                .ToList();
            return new WmsPickableOrdersResponse(orders, channels);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // EMİR AÇMA / ATAMA / İPTAL
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsPickingDetail> CreateAsync(WmsCreatePickingRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var orderIds = (request.OrderIds ?? []).Distinct().ToList();
            if (orderIds.Count == 0)
                throw WmsErrors.OperationInvalidRequest("En az bir sipariş seçilmelidir.");
            if (orderIds.Count > MaxOrdersPerPicking)
                throw WmsErrors.OperationInvalidRequest($"Bir emirde en çok {MaxOrdersPerPicking} sipariş olur.");

            var warehouse = await _lookup.GetWarehouseAsync(request.CompanyId, request.WarehouseCode, cancellationToken);
            var description = WmsOperationLookup.Clean(request.Description, 500);
            var priority = Math.Clamp(request.Priority, 0, 100);

            var pickingId = await _lookup.InTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;

                // 1) Siparişler "toplanıyor" yapılır: satırlar kilitlenir, aynı siparişi isteyen ikinci emir burada bekler.
                var orders = await _context.Set<WmsOrder>()
                    .Where(o => o.CompanyId == request.CompanyId && orderIds.Contains(o.Id))
                    .ToListAsync(ct);
                foreach (var order in orders.Where(o => o.WarehouseCode == warehouse.WarehouseCode && !o.IsCancelOrder && PickableOrderStatuses.Contains(o.StatusCode)))
                {
                    if (order.StatusCode != (byte)WmsOrderStatus.Picking)
                    {
                        order.StatusCode = (byte)WmsOrderStatus.Picking;
                        order.StatusDate = now;
                    }
                    order.LastUpdatedUserId = userId;
                    order.UpdatedDate = now;
                }
                await _context.SaveChangesAsync(ct);

                // 2) Kilit alındıktan sonra yeniden bakılır: başka emirde olan, kapanan ya da stoğu yetmeyen sipariş emre girmez.
                var candidates = await LoadCandidatesAsync(request.CompanyId, warehouse.WarehouseCode, orderIds, ct);
                var shelves = await AllocateAsync(request.CompanyId, warehouse.WarehouseCode, candidates, ct);
                var rejected = orders.Where(o => candidates.All(c => c.OrderId != o.Id || c.Reason is not null)).Select(o => o.OrderNumber)
                    .Concat(orderIds.Where(id => orders.All(o => o.Id != id)).Select(id => "?"))
                    .ToList();
                if (rejected.Count > 0)
                    throw WmsErrors.PickingOrdersUnavailable(string.Join(", ", rejected.Take(20)));

                // 3) Emir ve satırlar: her sipariş satırı rotadaki sırayla stoğu olan raflara bölünür.
                var number = await _codeSequenceService.NextNumberAsync(request.CompanyId, SequenceCode, userId, ct);
                var picking = new WmsPicking
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    OfficeCode = warehouse.OfficeCode,
                    WarehouseCode = warehouse.WarehouseCode,
                    StoreCode = warehouse.StoreCode,
                    PickingTypeCode = PickingTypeCode,
                    PickingNumber = string.Format(CultureInfo.InvariantCulture, "1-PK-{0}", number),
                    Status = (byte)(request.AssignedUserId is null ? WmsPickingStatus.Created : WmsPickingStatus.Assigned),
                    Priority = priority,
                    AssignedUserId = request.AssignedUserId,
                    Description = description,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                _context.Add(picking);

                foreach (var candidate in candidates)
                {
                    foreach (var line in candidate.Lines)
                    {
                        var remaining = line.Open;
                        foreach (var slot in shelves.GetValueOrDefault(line.Key) ?? [])
                        {
                            if (remaining == 0)
                                break;
                            var take = Math.Min(remaining, slot.Available);
                            if (take <= 0)
                                continue;
                            slot.Available -= take;
                            remaining -= take;
                            _context.Add(new WmsPickingLine
                            {
                                Id = Guid.NewGuid(),
                                PickingId = picking.Id,
                                OrderHeaderId = candidate.OrderId,
                                OrderLineId = line.OrderLineId,
                                CompanyId = request.CompanyId,
                                OfficeCode = warehouse.OfficeCode,
                                WarehouseCode = warehouse.WarehouseCode,
                                SuggestedShelfCode = slot.ShelfCode,
                                ItemCode = line.Key.ItemCode,
                                ColorCode = line.Key.ColorCode,
                                ItemDim1Code = line.Key.ItemDim1Code,
                                RequestedQuantity = take,
                                PickedQuantity = 0,
                                Status = (byte)WmsPickingLineStatus.Waiting,
                                CreatedUserId = userId,
                                LastUpdatedUserId = userId,
                                CreatedDate = now,
                                UpdatedDate = now
                            });
                        }

                        if (remaining > 0)
                            throw WmsErrors.PickingOrdersUnavailable(candidate.OrderNumber);
                    }
                }

                // Sipariş satırları da "toplanıyor"
                var lineIds = candidates.SelectMany(c => c.Lines).Select(l => l.OrderLineId).ToList();
                var orderLines = await _context.Set<WmsOrderLine>().Where(l => lineIds.Contains(l.Id)).ToListAsync(ct);
                foreach (var orderLine in orderLines.Where(l => l.StatusCode < (byte)WmsOrderStatus.Picking))
                {
                    orderLine.StatusCode = (byte)WmsOrderStatus.Picking;
                    orderLine.LastUpdatedUserId = userId;
                    orderLine.UpdatedDate = now;
                }

                return picking.Id;
            }, cancellationToken);

            return await GetDetailAsync(new WmsPickingActionRequest(request.CompanyId, pickingId), cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsPickingDetail> AssignAsync(WmsAssignPickingRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var picking = await LoadOpenPickingAsync(request.CompanyId, request.PickingId, cancellationToken);
            picking.AssignedUserId = request.UserId;
            if (picking.Status is (byte)WmsPickingStatus.Created or (byte)WmsPickingStatus.Assigned)
                picking.Status = (byte)(request.UserId is null ? WmsPickingStatus.Created : WmsPickingStatus.Assigned);
            Touch(picking, userId);
            await _context.SaveChangesAsync(cancellationToken);
            return await GetDetailAsync(new WmsPickingActionRequest(request.CompanyId, request.PickingId), cancellationToken);
        }

        /// <inheritdoc />
        public async Task CancelAsync(WmsPickingActionRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _lookup.InTransactionAsync(async ct =>
            {
                var picking = await LoadOpenPickingAsync(request.CompanyId, request.PickingId, ct);
                var lines = await _context.Set<WmsPickingLine>().AsNoTracking().Where(l => l.PickingId == picking.Id).ToListAsync(ct);
                if (lines.Any(l => l.PickedQuantity > 0))
                    throw WmsErrors.PickingHasPickedItems;

                var now = DateTime.UtcNow;
                picking.Status = (byte)WmsPickingStatus.Cancelled;
                Touch(picking, userId);

                // Siparişler emirden önceki durumuna döner: daha önce hiç toplanmamışsa onaylandı.
                var orderIds = lines.Select(l => l.OrderHeaderId).OfType<Guid>().Distinct().ToList();
                var orders = await _context.Set<WmsOrder>().Where(o => orderIds.Contains(o.Id)).ToListAsync(ct);
                var orderLines = await _context.Set<WmsOrderLine>().Where(l => orderIds.Contains(l.OrderHeaderId)).ToListAsync(ct);
                foreach (var order in orders.Where(o => o.StatusCode == (byte)WmsOrderStatus.Picking))
                {
                    var ownLines = orderLines.Where(l => l.OrderHeaderId == order.Id).ToList();
                    if (ownLines.Any(l => l.PickedQuantity > 0))
                        continue;
                    order.StatusCode = (byte)WmsOrderStatus.Approved;
                    order.StatusDate = now;
                    order.LastUpdatedUserId = userId;
                    order.UpdatedDate = now;
                    foreach (var line in ownLines.Where(l => l.StatusCode == (byte)WmsOrderStatus.Picking))
                    {
                        line.StatusCode = (byte)WmsOrderStatus.Approved;
                        line.LastUpdatedUserId = userId;
                        line.UpdatedDate = now;
                    }
                }

                return true;
            }, cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // LİSTE / DETAY
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<IReadOnlyList<WmsPickingSummary>> GetListAsync(WmsPickingListRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var query = _context.Set<WmsPicking>().AsNoTracking().Where(p => p.CompanyId == request.CompanyId);
            if (request.IsActive)
            {
                query = query.Where(p => WmsOperationLookup.ActivePickingStatuses.Contains(p.Status))
                    .OrderByDescending(p => p.Priority).ThenBy(p => p.CreatedDate);
            }
            else
            {
                var from = request.FromDate ?? DateTime.UtcNow.AddDays(-30);
                query = query.Where(p => ClosedPickingStatuses.Contains(p.Status) && p.CreatedDate >= from)
                    .OrderByDescending(p => p.CreatedDate);
            }

            var warehouseCode = WmsOperationLookup.Clean(request.WarehouseCode, 30);
            if (warehouseCode is not null)
                query = query.Where(p => p.WarehouseCode == warehouseCode);
            if (request.OnlyMine)
                query = query.Where(p => p.AssignedUserId == userId);

            var pickings = await query.Take(MaxList).ToListAsync(cancellationToken);
            var totals = await LoadTotalsAsync(pickings.Select(p => p.Id).ToList(), cancellationToken);
            return pickings.Select(p => ToSummary(p, totals.GetValueOrDefault(p.Id))).ToList();
        }

        /// <inheritdoc />
        public async Task<WmsPickingDetail> GetDetailAsync(WmsPickingActionRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var picking = await _context.Set<WmsPicking>().AsNoTracking()
                              .FirstOrDefaultAsync(p => p.Id == request.PickingId && p.CompanyId == request.CompanyId, cancellationToken)
                          ?? throw WmsErrors.PickingNotFound;
            return await BuildDetailAsync(picking, cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TOPLAMA (OKUTMA / EKSİK / BİTİR)
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsPickScanResult> ScanAsync(WmsPickScanRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Quantity is <= 0 or > MaxScanQuantity)
                throw WmsErrors.OperationInvalidRequest($"Adet 1 ile {MaxScanQuantity} arasında olmalıdır.");

            var scanned = await _lookup.ResolveBarcodeAsync(request.CompanyId, request.Barcode, cancellationToken);
            var key = scanned.Key;
            var quantity = checked(request.Quantity * scanned.Multiplier);

            var shelfCode = await _lookup.InTransactionAsync(async ct =>
            {
                var picking = await LoadOpenPickingAsync(request.CompanyId, request.PickingId, ct);
                var shelf = await _lookup.GetShelfAsync(request.CompanyId, picking.WarehouseCode, request.Shelf, ct);
                var basketCode = await ResolveBasketAsync(request.CompanyId, picking.WarehouseCode, request.BasketCode, ct);

                var lines = await _context.Set<WmsPickingLine>()
                    .Where(l => l.PickingId == picking.Id && l.ItemCode == key.ItemCode && l.ColorCode == key.ColorCode
                                && l.ItemDim1Code == key.ItemDim1Code && l.Status != (byte)WmsPickingLineStatus.NotFound
                                && l.RequestedQuantity > l.PickedQuantity)
                    .ToListAsync(ct);
                // Önce okutulan rafa önerilen satırlar, sonra ötekiler (ürün başka raftan da alınabilir)
                lines = lines.OrderBy(l => l.SuggestedShelfCode == shelf.ShelfCode ? 0 : 1).ThenBy(l => l.CreatedDate).ThenBy(l => l.Id).ToList();
                var open = lines.Sum(l => l.RequestedQuantity - l.PickedQuantity);
                if (open == 0)
                    throw WmsErrors.PickingItemNotNeeded(key.Label);
                if (quantity > open)
                    throw WmsErrors.OperationInvalidRequest($"{key.Label} bu emirde en çok {open} adet toplanacak.");

                var now = DateTime.UtcNow;
                var orderLineIds = lines.Select(l => l.OrderLineId).OfType<Guid>().ToList();
                var orderLines = await _context.Set<WmsOrderLine>().Where(l => orderLineIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
                var moves = new List<(Guid? OrderId, WmsShelfMoveLine Move)>();
                var remaining = quantity;
                foreach (var line in lines)
                {
                    if (remaining == 0)
                        break;
                    var take = Math.Min(remaining, line.RequestedQuantity - line.PickedQuantity);
                    remaining -= take;
                    line.PickedQuantity += take;
                    line.Status = (byte)(line.PickedQuantity >= line.RequestedQuantity ? WmsPickingLineStatus.Done : WmsPickingLineStatus.Partial);
                    line.BasketCode = basketCode ?? line.BasketCode;
                    line.LastUpdatedUserId = userId;
                    line.UpdatedDate = now;
                    if (line.OrderLineId is { } orderLineId && orderLines.TryGetValue(orderLineId, out var orderLine))
                    {
                        orderLine.PickedQuantity += take;
                        orderLine.LastUpdatedUserId = userId;
                        orderLine.UpdatedDate = now;
                    }

                    moves.Add((line.OrderHeaderId, new WmsShelfMoveLine(key.ItemCode, take)
                    {
                        ColorCode = key.ColorCode,
                        ItemDim1Code = key.ItemDim1Code,
                        Barcode = scanned.Barcode,
                        FromShelfCode = shelf.ShelfCode,
                        BasketCode = basketCode,
                        PickingLineId = line.Id
                    }));
                }

                if (picking.Status is (byte)WmsPickingStatus.Created or (byte)WmsPickingStatus.Assigned)
                {
                    picking.Status = (byte)WmsPickingStatus.Started;
                    picking.StartedDate = now;
                }
                // Atanmamış emri okutan toplayıcı üstlenir
                picking.AssignedUserId ??= userId;
                Touch(picking, userId);
                await _context.SaveChangesAsync(ct);

                // Raftan sepete: raf stoğu düşer, hareket siparişe bağlanır (sipariş başına bir hareket kaydı).
                foreach (var group in moves.GroupBy(m => m.OrderId))
                {
                    await _stockService.MoveOnShelvesAsync(
                        new WmsShelfMoveRequest(request.CompanyId, picking.WarehouseCode, group.Select(m => m.Move).ToList())
                        {
                            ReferenceType = group.Key is null ? WmsShelfReferenceType.Manual : WmsShelfReferenceType.Order,
                            ReferenceId = group.Key,
                            PickingId = picking.Id
                        },
                        userId, ct);
                }

                return shelf.ShelfCode;
            }, cancellationToken);

            var detail = await GetDetailAsync(new WmsPickingActionRequest(request.CompanyId, request.PickingId), cancellationToken);
            var item = (await _lookup.DescribeAsync(request.CompanyId, [key], cancellationToken))[key];
            return new WmsPickScanResult(item, quantity, shelfCode, detail);
        }

        /// <inheritdoc />
        public async Task<WmsPickingDetail> MarkMissingAsync(WmsPickMissingRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var picking = await LoadOpenPickingAsync(request.CompanyId, request.PickingId, cancellationToken);
            var line = await _context.Set<WmsPickingLine>()
                           .FirstOrDefaultAsync(l => l.Id == request.PickingLineId && l.PickingId == picking.Id, cancellationToken)
                       ?? throw WmsErrors.OperationInvalidRequest("Emir satırı bulunamadı.");
            if (line.PickedQuantity >= line.RequestedQuantity)
                throw WmsErrors.OperationInvalidRequest("Bu satır toplanmış; eksik bildirilemez.");

            line.Status = (byte)WmsPickingLineStatus.NotFound;
            line.LastUpdatedUserId = userId;
            line.UpdatedDate = DateTime.UtcNow;
            Touch(picking, userId);
            await _context.SaveChangesAsync(cancellationToken);
            return await BuildDetailAsync(picking, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsPickingDetail> CompleteAsync(WmsPickingActionRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _lookup.InTransactionAsync(async ct =>
            {
                var picking = await LoadOpenPickingAsync(request.CompanyId, request.PickingId, ct);
                var lines = await _context.Set<WmsPickingLine>().AsNoTracking().Where(l => l.PickingId == picking.Id).ToListAsync(ct);
                var openCount = lines.Count(l => l.Status != (byte)WmsPickingLineStatus.NotFound && l.PickedQuantity < l.RequestedQuantity);
                if (openCount > 0)
                    throw WmsErrors.PickingHasOpenLines(openCount);

                var now = DateTime.UtcNow;
                var isPartial = lines.Any(l => l.Status == (byte)WmsPickingLineStatus.NotFound && l.PickedQuantity < l.RequestedQuantity);
                picking.Status = (byte)(isPartial ? WmsPickingStatus.Partial : WmsPickingStatus.Done);
                picking.CompletedDate = now;
                picking.StartedDate ??= now;
                Touch(picking, userId);

                // Bütün ürünleri toplanan sipariş "toplandı"; eksiği kalan "toplanıyor"da kalır, yeniden toplanabilir.
                var orderIds = lines.Select(l => l.OrderHeaderId).OfType<Guid>().Distinct().ToList();
                var orders = await _context.Set<WmsOrder>().Where(o => orderIds.Contains(o.Id)).ToListAsync(ct);
                var orderLines = await _context.Set<WmsOrderLine>().Where(l => orderIds.Contains(l.OrderHeaderId)).ToListAsync(ct);
                foreach (var order in orders.Where(o => o.StatusCode == (byte)WmsOrderStatus.Picking))
                {
                    var productLines = orderLines.Where(l => l.OrderHeaderId == order.Id && IsProductLine(l.ItemTypeCode)).ToList();
                    if (productLines.Any(l => l.Quantity - l.CancelQuantity - l.PickedQuantity > 0))
                        continue;

                    order.StatusCode = (byte)WmsOrderStatus.Picked;
                    order.StatusDate = now;
                    order.LastUpdatedUserId = userId;
                    order.UpdatedDate = now;
                    foreach (var line in productLines.Where(l => l.StatusCode < (byte)WmsOrderStatus.Picked))
                    {
                        line.StatusCode = (byte)WmsOrderStatus.Picked;
                        line.LastUpdatedUserId = userId;
                        line.UpdatedDate = now;
                    }
                }

                return true;
            }, cancellationToken);

            return await GetDetailAsync(request, cancellationToken);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Toplanabilir siparişleri ve açık satırlarını okur (acil olan önce).</summary>
        private async Task<List<Candidate>> LoadCandidatesAsync(Guid companyId, string warehouseCode, IReadOnlyCollection<Guid>? orderIds, CancellationToken ct)
        {
            var activeOrderIds = from l in _context.Set<WmsPickingLine>()
                                 join p in _context.Set<WmsPicking>() on l.PickingId equals p.Id
                                 where l.CompanyId == companyId && l.OrderHeaderId != null && WmsOperationLookup.ActivePickingStatuses.Contains(p.Status)
                                 select l.OrderHeaderId!.Value;

            var orders = _context.Set<WmsOrder>().AsNoTracking()
                .Where(o => o.CompanyId == companyId && o.WarehouseCode == warehouseCode && !o.IsCancelOrder
                            && PickableOrderStatuses.Contains(o.StatusCode) && !activeOrderIds.Contains(o.Id));
            if (orderIds is not null)
                orders = orders.Where(o => orderIds.Contains(o.Id));

            var orderRows = await orders
                .OrderBy(o => o.AgreedDeliveryDate == null ? 1 : 0).ThenBy(o => o.AgreedDeliveryDate)
                .ThenBy(o => o.OrderDate).ThenBy(o => o.OrderTime).ThenBy(o => o.OrderNumber)
                .Select(o => new { o.Id, o.OrderNumber, o.OrderDate, o.SalesChannel, o.CurrAccTypeCode, o.CurrAccCode, o.AgreedDeliveryDate })
                .Take(MaxCandidates)
                .ToListAsync(ct);
            if (orderRows.Count == 0)
                return [];

            var ids = orderRows.Select(o => o.Id).ToList();
            var service = (byte)WmsItemTypeCode.Service;
            var lineRows = await _context.Set<WmsOrderLine>().AsNoTracking()
                .Where(l => ids.Contains(l.OrderHeaderId) && (l.ItemTypeCode == null || l.ItemTypeCode != service)
                            && l.Quantity - l.CancelQuantity - l.PickedQuantity > 0)
                .Select(l => new { l.Id, l.OrderHeaderId, l.SortOrder, l.ItemCode, l.ColorCode, l.ItemDim1Code, Open = l.Quantity - l.CancelQuantity - l.PickedQuantity })
                .ToListAsync(ct);
            var linesByOrder = lineRows.GroupBy(l => l.OrderHeaderId).ToDictionary(g => g.Key, g => g.OrderBy(l => l.SortOrder).ToList());

            var result = new List<Candidate>();
            foreach (var order in orderRows)
            {
                // Toplanacak ürünü kalmamış sipariş (toplandı, paketlenmeyi bekliyor) listede yer almaz.
                if (!linesByOrder.TryGetValue(order.Id, out var orderLines))
                    continue;

                var candidate = new Candidate(order.Id, order.OrderNumber, order.OrderDate, order.SalesChannel, order.CurrAccTypeCode,
                    order.CurrAccCode, order.AgreedDeliveryDate,
                    orderLines.Where(l => l.ItemCode is not null)
                        .Select(l => new CandidateLine(l.Id, new WmsItemKey(l.ItemCode!, l.ColorCode, l.ItemDim1Code), l.Open)).ToList());
                if (orderLines.Any(l => l.ItemCode is null))
                    candidate.Reason = "Ürünü katalogla eşleşmeyen satır var.";
                result.Add(candidate);
            }

            return result;
        }

        /// <summary>
        /// Rafların toplanabilir adedini (raf stoğu − açık emirlerin bekleyeni) siparişlere sırayla dağıtır; yetmeyen siparişin
        /// <see cref="Candidate.Reason"/>'ı yazılır. Dönen raf listesi ürün başına rota sırasındadır ve stoğu yeten siparişlerin
        /// payı düşülmemiştir (emir satırları buradan bölünür).
        /// </summary>
        private async Task<Dictionary<WmsItemKey, List<ShelfSlot>>> AllocateAsync(Guid companyId, string warehouseCode, List<Candidate> candidates, CancellationToken ct)
        {
            var itemCodes = candidates.SelectMany(c => c.Lines).Select(l => l.Key.ItemCode).Distinct().ToList();
            if (itemCodes.Count == 0)
                return [];

            var stock = await _lookup.GetShelfStockAsync(companyId, warehouseCode, itemCodes, null, ct);
            var reserved = (await _lookup.GetReservedAsync(companyId, warehouseCode, itemCodes, null, ct))
                .ToDictionary(r => (r.ShelfCode, r.Key), r => r.Quantity);
            var order = await _lookup.GetShelfOrderAsync(companyId, warehouseCode, stock.Select(s => s.ShelfCode).Distinct().ToList(), ct);

            var shelves = stock
                .Select(s => new ShelfSlot(s.ShelfCode, s.Key, order.GetValueOrDefault(s.ShelfCode).PickSequence,
                    s.Quantity - reserved.GetValueOrDefault((s.ShelfCode, s.Key))))
                .Where(s => s.Available > 0)
                .GroupBy(s => s.Key)
                .ToDictionary(g => g.Key, g => g.OrderBy(s => s.PickSequence ?? int.MaxValue).ThenBy(s => s.ShelfCode, StringComparer.Ordinal).ToList());

            var left = shelves.ToDictionary(p => p.Key, p => p.Value.Sum(s => s.Available));
            foreach (var candidate in candidates.Where(c => c.Reason is null))
            {
                var need = candidate.Lines.GroupBy(l => l.Key).Select(g => (Key: g.Key, Quantity: g.Sum(l => l.Open))).ToList();
                var missing = need.Where(n => left.GetValueOrDefault(n.Key) < n.Quantity).Select(n => n.Key.Label).ToList();
                if (missing.Count > 0)
                {
                    candidate.Reason = "Rafta stok yok: " + string.Join(", ", missing.Take(5));
                    continue;
                }

                foreach (var (key, quantity) in need)
                    left[key] -= quantity;
            }

            return shelves;
        }

        private async Task<WmsPicking> LoadOpenPickingAsync(Guid companyId, Guid pickingId, CancellationToken ct)
        {
            var picking = await _context.Set<WmsPicking>().FirstOrDefaultAsync(p => p.Id == pickingId && p.CompanyId == companyId, ct)
                          ?? throw WmsErrors.PickingNotFound;
            if (ClosedPickingStatuses.Contains(picking.Status))
                throw WmsErrors.PickingClosed;
            return picking;
        }

        /// <summary>Okutulan sepet (kodu ya da barkodu); boşsa sepetsiz toplanır.</summary>
        private async Task<string?> ResolveBasketAsync(Guid companyId, string warehouseCode, string? basket, CancellationToken ct)
        {
            var value = WmsOperationLookup.Clean(basket, 100);
            if (value is null)
                return null;
            return await _context.Set<WmsPickingBasket>().AsNoTracking()
                       .Where(b => b.CompanyId == companyId && b.WarehouseCode == warehouseCode && b.IsActive
                                   && (b.BasketCode == value || b.BasketBarcode == value))
                       .Select(b => b.BasketCode)
                       .FirstOrDefaultAsync(ct)
                   ?? throw WmsErrors.OperationInvalidRequest($"'{value}' sepeti bu depoda tanımlı değil.");
        }

        private async Task<Dictionary<Guid, PickingTotals>> LoadTotalsAsync(List<Guid> pickingIds, CancellationToken ct)
        {
            if (pickingIds.Count == 0)
                return [];
            var notFound = (byte)WmsPickingLineStatus.NotFound;
            var rows = await _context.Set<WmsPickingLine>().AsNoTracking()
                .Where(l => pickingIds.Contains(l.PickingId))
                .GroupBy(l => l.PickingId)
                .Select(g => new
                {
                    PickingId = g.Key,
                    OrderCount = g.Select(l => l.OrderHeaderId).Distinct().Count(),
                    Requested = g.Sum(l => l.RequestedQuantity),
                    Picked = g.Sum(l => l.PickedQuantity),
                    Missing = g.Sum(l => l.Status == notFound ? l.RequestedQuantity - l.PickedQuantity : 0)
                })
                .ToListAsync(ct);
            return rows.ToDictionary(r => r.PickingId, r => new PickingTotals(r.OrderCount, r.Requested, r.Picked, r.Missing));
        }

        private async Task<WmsPickingDetail> BuildDetailAsync(WmsPicking picking, CancellationToken ct)
        {
            var lines = await _context.Set<WmsPickingLine>().AsNoTracking().Where(l => l.PickingId == picking.Id).ToListAsync(ct);
            var orderIds = lines.Select(l => l.OrderHeaderId).OfType<Guid>().Distinct().ToList();
            var numbers = await _context.Set<WmsOrder>().AsNoTracking()
                .Where(o => orderIds.Contains(o.Id))
                .Select(o => new { o.Id, o.OrderNumber })
                .ToDictionaryAsync(o => o.Id, o => o.OrderNumber, ct);
            var slots = Slots(numbers);
            var keys = lines.Select(l => new WmsItemKey(l.ItemCode, l.ColorCode, l.ItemDim1Code)).ToList();
            var items = await _lookup.DescribeAsync(picking.CompanyId, keys, ct);
            var shelfOrder = await _lookup.GetShelfOrderAsync(picking.CompanyId, picking.WarehouseCode,
                lines.Select(l => l.SuggestedShelfCode).OfType<string>().Distinct().ToList(), ct);

            var views = lines
                .Select(l => new WmsPickingLineView(
                    l.Id,
                    l.OrderHeaderId,
                    l.OrderHeaderId is { } id ? numbers.GetValueOrDefault(id) : null,
                    l.OrderHeaderId is { } slotId ? slots.GetValueOrDefault(slotId) : 0,
                    items[new WmsItemKey(l.ItemCode, l.ColorCode, l.ItemDim1Code)],
                    l.SuggestedShelfCode,
                    l.SuggestedShelfCode is null ? null : shelfOrder.GetValueOrDefault(l.SuggestedShelfCode).PickSequence,
                    l.RequestedQuantity,
                    l.PickedQuantity,
                    (WmsPickingLineStatus)l.Status,
                    l.BasketCode))
                .OrderBy(v => v.PickSequence ?? int.MaxValue).ThenBy(v => v.ShelfCode, StringComparer.Ordinal)
                .ThenBy(v => v.Item.ItemCode, StringComparer.Ordinal).ThenBy(v => v.Slot)
                .ToList();

            var totals = new PickingTotals(orderIds.Count, lines.Sum(l => l.RequestedQuantity), lines.Sum(l => l.PickedQuantity),
                lines.Where(l => l.Status == (byte)WmsPickingLineStatus.NotFound).Sum(l => l.RequestedQuantity - l.PickedQuantity));
            return new WmsPickingDetail(ToSummary(picking, totals), views);
        }

        /// <summary>Siparişin emirdeki sırası (sipariş numarasına göre; ayrıştırma gözü / paketlemedeki numara).</summary>
        internal static Dictionary<Guid, int> Slots(Dictionary<Guid, string> orderNumbers)
            => orderNumbers.OrderBy(o => o.Value, StringComparer.Ordinal).Select((o, i) => (o.Key, Slot: i + 1)).ToDictionary(x => x.Key, x => x.Slot);

        private static bool IsProductLine(byte? itemTypeCode) => itemTypeCode != (byte)WmsItemTypeCode.Service;

        private static WmsPickingSummary ToSummary(WmsPicking p, PickingTotals? totals) => new(
            p.Id, p.PickingNumber, p.WarehouseCode, (WmsPickingStatus)p.Status, p.Priority, p.AssignedUserId,
            totals?.OrderCount ?? 0, totals?.Requested ?? 0, totals?.Picked ?? 0, totals?.Missing ?? 0,
            p.Description, p.CreatedDate, p.StartedDate, p.CompletedDate);

        private static void Touch(WmsPicking picking, Guid userId)
        {
            picking.LastUpdatedUserId = userId;
            picking.UpdatedDate = DateTime.UtcNow;
        }

        private sealed class Candidate(Guid orderId, string orderNumber, DateOnly orderDate, string? salesChannel, byte currAccTypeCode,
            string currAccCode, DateTime? agreedDeliveryDate, List<CandidateLine> lines)
        {
            public Guid OrderId { get; } = orderId;
            public string OrderNumber { get; } = orderNumber;
            public DateOnly OrderDate { get; } = orderDate;
            public string? SalesChannel { get; } = salesChannel;
            public byte CurrAccTypeCode { get; } = currAccTypeCode;
            public string CurrAccCode { get; } = currAccCode;
            public DateTime? AgreedDeliveryDate { get; } = agreedDeliveryDate;
            public List<CandidateLine> Lines { get; } = lines;
            public string? Reason { get; set; }
        }

        private sealed record CandidateLine(Guid OrderLineId, WmsItemKey Key, int Open);

        private sealed class ShelfSlot(string shelfCode, WmsItemKey key, int? pickSequence, int available)
        {
            public string ShelfCode { get; } = shelfCode;
            public WmsItemKey Key { get; } = key;
            public int? PickSequence { get; } = pickSequence;
            public int Available { get; set; } = available;
        }

        private sealed record PickingTotals(int OrderCount, int Requested, int Picked, int Missing);
    }
}
