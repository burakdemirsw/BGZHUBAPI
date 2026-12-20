using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Operations;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Operations
{
    /// <summary>Ürünün depo anahtarı (parti kullanılmaz).</summary>
    internal readonly record struct WmsItemKey(string ItemCode, string? ColorCode, string? ItemDim1Code)
    {
        public string Label => string.Join(" / ", new[] { ItemCode, ColorCode, ItemDim1Code }.Where(p => !string.IsNullOrEmpty(p)));
    }

    /// <summary>Okutulan barkodun ürünü; <c>Multiplier</c> barkodun içindeki adettir (koli barkodu).</summary>
    internal sealed record WmsScannedItem(WmsItemKey Key, string Barcode, int Multiplier);

    /// <summary>
    /// Raf, toplama ve paketleme ekranlarının ortak okumaları: depo / raf / barkod çözümü, ürün adı ve görseli, raf stoğu ve
    /// açık emirlerde toplanmayı bekleyen (ayrılmış) adet. Yazma yapmaz; stok yalnız stok motorundan değişir.
    /// </summary>
    internal sealed class WmsOperationLookup
    {
        private const string TrLang = "TR";

        /// <summary>Açık (bitmemiş, iptal edilmemiş) emir durumları.</summary>
        public static readonly byte[] ActivePickingStatuses =
            [(byte)WmsPickingStatus.Created, (byte)WmsPickingStatus.Assigned, (byte)WmsPickingStatus.Started];

        private readonly WmsDbContext _context;

        public WmsOperationLookup(WmsDbContext context)
        {
            _context = context;
        }

        public async Task<WmsWarehouse> GetWarehouseAsync(Guid companyId, string? warehouseCode, CancellationToken ct)
        {
            var code = warehouseCode?.Trim();
            if (string.IsNullOrEmpty(code))
                throw WmsErrors.OperationInvalidRequest("Depo seçilmelidir.");

            return await _context.Set<WmsWarehouse>().AsNoTracking()
                       .FirstOrDefaultAsync(w => w.CompanyId == companyId && w.WarehouseCode == code && w.IsActive, ct)
                   ?? throw WmsErrors.StockWarehouseNotFound(code);
        }

        /// <summary>Rafı kodu ya da barkoduyla bulur.</summary>
        public async Task<WmsShelf> GetShelfAsync(Guid companyId, string warehouseCode, string? shelf, CancellationToken ct)
        {
            var value = shelf?.Trim();
            if (string.IsNullOrEmpty(value))
                throw WmsErrors.OperationInvalidRequest("Raf okutulmalıdır.");

            return await _context.Set<WmsShelf>().AsNoTracking()
                       .Where(s => s.CompanyId == companyId && s.WarehouseCode == warehouseCode && s.IsActive
                                   && (s.ShelfCode == value || s.ShelfBarcode == value))
                       .OrderBy(s => s.ShelfCode == value ? 0 : 1)
                       .FirstOrDefaultAsync(ct)
                   ?? throw WmsErrors.OperationShelfNotFound(value);
        }

        public async Task<WmsScannedItem> ResolveBarcodeAsync(Guid companyId, string? barcode, CancellationToken ct)
        {
            var value = barcode?.Trim();
            if (string.IsNullOrEmpty(value))
                throw WmsErrors.OperationInvalidRequest("Ürün barkodu okutulmalıdır.");

            var row = await _context.Set<WmsItemBarcode>().AsNoTracking()
                          .FirstOrDefaultAsync(b => b.CompanyId == companyId && b.Barcode == value, ct)
                      ?? throw WmsErrors.OperationBarcodeNotFound(value);
            return new WmsScannedItem(new WmsItemKey(row.ItemCode, row.ColorCode, row.ItemDim1Code), row.Barcode, Math.Max(row.Quantity, 1));
        }

        /// <summary>Ürünlerin ekrandaki bilgisi: Türkçe adı, varsayılan barkodu ve görseli.</summary>
        public async Task<Dictionary<WmsItemKey, WmsOperationItem>> DescribeAsync(Guid companyId, IEnumerable<WmsItemKey> keys, CancellationToken ct)
        {
            var list = keys.Distinct().ToList();
            var result = new Dictionary<WmsItemKey, WmsOperationItem>();
            if (list.Count == 0)
                return result;

            var itemCodes = list.Select(k => k.ItemCode).Distinct().ToList();
            var descriptions = await _context.Set<WmsItemDescription>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == TrLang && itemCodes.Contains(d.ItemCode))
                .Select(d => new { d.ItemCode, d.ItemDescription })
                .ToListAsync(ct);
            var barcodes = await _context.Set<WmsItemBarcode>().AsNoTracking()
                .Where(b => b.CompanyId == companyId && itemCodes.Contains(b.ItemCode))
                .Select(b => new { b.ItemCode, b.ColorCode, b.ItemDim1Code, b.Barcode, b.IsDefault, b.Quantity })
                .ToListAsync(ct);
            var images = await _context.Set<WmsItemImage>().AsNoTracking()
                .Where(i => i.CompanyId == companyId && i.IsActive && itemCodes.Contains(i.ItemCode))
                .Select(i => new { i.ItemCode, i.ColorCode, i.ItemDim1Code, i.ImageUrl, i.IsDefault, i.SortOrder })
                .ToListAsync(ct);

            var names = descriptions.GroupBy(d => d.ItemCode).ToDictionary(g => g.Key, g => g.First().ItemDescription);
            foreach (var key in list)
            {
                var barcode = barcodes
                    .Where(b => b.ItemCode == key.ItemCode && b.ColorCode == key.ColorCode && b.ItemDim1Code == key.ItemDim1Code)
                    .OrderByDescending(b => b.IsDefault).ThenBy(b => b.Quantity).ThenBy(b => b.Barcode, StringComparer.Ordinal)
                    .Select(b => b.Barcode)
                    .FirstOrDefault();
                // Görsel önce varyantın, yoksa rengin, yoksa ürünün
                var image = images
                    .Where(i => i.ItemCode == key.ItemCode && (i.ColorCode == null || i.ColorCode == key.ColorCode)
                                && (i.ItemDim1Code == null || i.ItemDim1Code == key.ItemDim1Code))
                    .OrderByDescending(i => (i.ColorCode != null ? 2 : 0) + (i.ItemDim1Code != null ? 1 : 0))
                    .ThenByDescending(i => i.IsDefault).ThenBy(i => i.SortOrder)
                    .Select(i => i.ImageUrl)
                    .FirstOrDefault();
                result[key] = new WmsOperationItem(key.ItemCode, key.ColorCode, key.ItemDim1Code, names.GetValueOrDefault(key.ItemCode), barcode, image);
            }

            return result;
        }

        /// <summary>Depodaki raf stoğu (sıfırdan büyük olanlar); <paramref name="itemCodes"/> verilirse yalnız o ürünler.</summary>
        public async Task<List<ShelfQuantity>> GetShelfStockAsync(Guid companyId, string warehouseCode, IReadOnlyCollection<string>? itemCodes,
            string? shelfCode, CancellationToken ct)
        {
            var query = _context.Set<WmsShelfStock>().AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.WarehouseCode == warehouseCode && s.In_Quantity - s.Out_Quantity > 0);
            if (itemCodes is not null)
                query = query.Where(s => itemCodes.Contains(s.ItemCode));
            if (shelfCode is not null)
                query = query.Where(s => s.ShelfCode == shelfCode);

            var rows = await query
                .GroupBy(s => new { s.ShelfCode, s.ItemCode, s.ColorCode, s.ItemDim1Code })
                .Select(g => new { g.Key.ShelfCode, g.Key.ItemCode, g.Key.ColorCode, g.Key.ItemDim1Code, Quantity = g.Sum(s => s.In_Quantity - s.Out_Quantity) })
                .ToListAsync(ct);
            return rows.Select(r => new ShelfQuantity(r.ShelfCode, new WmsItemKey(r.ItemCode, r.ColorCode, r.ItemDim1Code), r.Quantity)).ToList();
        }

        /// <summary>
        /// Açık emirlerde rafından toplanmayı bekleyen adet (raf + ürün başına). Raf Takip'teki gibi kesin ayırma tablosu yoktur:
        /// toplanabilir adet = raf stoğu − bu adet.
        /// </summary>
        public async Task<List<ShelfQuantity>> GetReservedAsync(Guid companyId, string warehouseCode, IReadOnlyCollection<string>? itemCodes,
            Guid? exceptPickingId, CancellationToken ct)
        {
            var lines = _context.Set<WmsPickingLine>().AsNoTracking()
                .Where(l => l.CompanyId == companyId && l.WarehouseCode == warehouseCode && l.SuggestedShelfCode != null
                            && l.Status != (byte)WmsPickingLineStatus.NotFound && l.RequestedQuantity > l.PickedQuantity);
            if (itemCodes is not null)
                lines = lines.Where(l => itemCodes.Contains(l.ItemCode));
            if (exceptPickingId is { } except)
                lines = lines.Where(l => l.PickingId != except);

            var rows = await (from l in lines
                              join p in _context.Set<WmsPicking>().AsNoTracking() on l.PickingId equals p.Id
                              where ActivePickingStatuses.Contains(p.Status)
                              group l by new { l.SuggestedShelfCode, l.ItemCode, l.ColorCode, l.ItemDim1Code } into g
                              select new
                              {
                                  g.Key.SuggestedShelfCode,
                                  g.Key.ItemCode,
                                  g.Key.ColorCode,
                                  g.Key.ItemDim1Code,
                                  Quantity = g.Sum(l => l.RequestedQuantity - l.PickedQuantity)
                              })
                .ToListAsync(ct);
            return rows.Select(r => new ShelfQuantity(r.SuggestedShelfCode!, new WmsItemKey(r.ItemCode, r.ColorCode, r.ItemDim1Code), r.Quantity)).ToList();
        }

        /// <summary>Rafların toplama sırası (PickSequence, yoksa en sona).</summary>
        public async Task<Dictionary<string, (int? PickSequence, string? Zone)>> GetShelfOrderAsync(Guid companyId, string warehouseCode,
            IReadOnlyCollection<string> shelfCodes, CancellationToken ct)
        {
            if (shelfCodes.Count == 0)
                return [];
            var rows = await _context.Set<WmsShelf>().AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.WarehouseCode == warehouseCode && shelfCodes.Contains(s.ShelfCode))
                .Select(s => new { s.ShelfCode, s.PickSequence, s.Zone })
                .ToListAsync(ct);
            return rows.ToDictionary(r => r.ShelfCode, r => (r.PickSequence, r.Zone), StringComparer.Ordinal);
        }

        /// <summary>Carilerin Türkçe adı (sipariş listelerinde müşteri adı).</summary>
        public async Task<Dictionary<(byte, string), string>> GetCurrAccNamesAsync(Guid companyId, IEnumerable<(byte Type, string Code)> currAccs,
            CancellationToken ct)
        {
            var codes = currAccs.Select(c => c.Code).Distinct().ToList();
            if (codes.Count == 0)
                return [];
            var rows = await _context.Set<WmsCurrAccDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == TrLang && codes.Contains(d.CurrAccCode))
                .Select(d => new { d.CurrAccTypeCode, d.CurrAccCode, d.CurrAccDescription })
                .ToListAsync(ct);
            return rows.GroupBy(r => (r.CurrAccTypeCode, r.CurrAccCode)).ToDictionary(g => g.Key, g => g.First().CurrAccDescription);
        }

        /// <summary>
        /// İşi tek veritabanı işleminde çalıştırır (stok motoru bu işleme katılır). Bağlantı hatasında baştan denenir; her denemede
        /// izlenen kayıtlar atılır, iş kendi verisini yeniden okur.
        /// </summary>
        public Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return strategy.ExecuteAsync(async ct =>
            {
                _context.ChangeTracker.Clear();
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                try
                {
                    var result = await work(ct);
                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                    return result;
                }
                catch
                {
                    _context.ChangeTracker.Clear();
                    throw;
                }
            }, cancellationToken);
        }

        public static string? Clean(string? value, int maxLength)
        {
            var text = value?.Trim();
            return string.IsNullOrEmpty(text) ? null : text.Length <= maxLength ? text : text[..maxLength];
        }
    }

    internal sealed record ShelfQuantity(string ShelfCode, WmsItemKey Key, int Quantity);
}
