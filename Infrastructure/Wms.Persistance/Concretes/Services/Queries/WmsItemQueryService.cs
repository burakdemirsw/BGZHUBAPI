using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Item;
using Wms.Application.DTOs.Order;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Ürün liste/detay ekranlarının okuma servisi. Ürün kartı ItemCode ile açıklama, varyant, barkod,
    /// fiyat, öznitelik, not, stok ve sipariş satırı tablolarına bağlandığı için <see cref="WmsDbContext"/>
    /// üzerinden salt okunur sorgu yapar; kayıt yazmaz. Stok, WmsStock hareketlerinin giriş − çıkış toplamıdır.
    /// </summary>
    public sealed class WmsItemQueryService : IWmsItemQueryService
    {
        private const string Lang = WmsDefaults.LangCode;
        private const int RecentOrderCount = 10;

        private readonly WmsDbContext _context;
        private readonly IWmsOrderQueryService _orderQueryService;

        public WmsItemQueryService(WmsDbContext context, IWmsOrderQueryService orderQueryService)
        {
            _context = context;
            _orderQueryService = orderQueryService;
        }

        // ══════════════════════════════════════════════════════════════
        // Liste
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<PagedResult<WmsItemListItem>> GetListAsync(WmsItemListRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            var query = ApplyFilters(
                _context.Set<WmsItem>().AsNoTracking().Where(i => i.CompanyId == request.CompanyId),
                request);

            var totalCount = await query.CountAsync(cancellationToken);

            var descriptions = _context.Set<WmsItemDescription>();
            var variants = _context.Set<WmsItemVariant>();
            var images = _context.Set<WmsItemImage>();
            var barcodes = _context.Set<WmsItemBarcode>();
            var stocks = _context.Set<WmsStock>();

            var rows = await ApplySorting(query, request)
                .Page(pageNumber, pageSize)
                .Select(i => new
                {
                    Item = i,
                    ItemDescription = descriptions
                        .Where(d => d.CompanyId == i.CompanyId && d.ItemCode == i.ItemCode && d.LangCode == Lang)
                        .Select(d => d.ItemDescription)
                        .FirstOrDefault(),
                    // Kapak: genel görsel, yoksa herhangi bir renk/bedenin kapağı (WmsItemImageLookup.FindCardImageUrl ile aynı sıra).
                    ImageUrl = images
                        .Where(m => m.CompanyId == i.CompanyId && m.ItemCode == i.ItemCode && m.IsActive)
                        .OrderBy(m => m.ColorCode != null)
                        .ThenBy(m => m.ItemDim1Code != null)
                        .ThenBy(m => m.BatchCode != null)
                        .ThenByDescending(m => m.IsDefault)
                        .ThenBy(m => m.SortOrder)
                        .Select(m => m.ImageUrl)
                        .FirstOrDefault(),
                    VariantCount = variants.Count(v => v.CompanyId == i.CompanyId && v.ItemCode == i.ItemCode),
                    BarcodeCount = barcodes.Count(b => b.CompanyId == i.CompanyId && b.ItemCode == i.ItemCode),
                    DefaultBarcode = barcodes
                        .Where(b => b.CompanyId == i.CompanyId && b.ItemCode == i.ItemCode)
                        .OrderByDescending(b => b.IsDefault)
                        .ThenBy(b => b.CreatedDate)
                        .Select(b => b.Barcode)
                        .FirstOrDefault(),
                    StockQuantity = stocks
                        .Where(s => s.CompanyId == i.CompanyId && s.ItemCode == i.ItemCode)
                        .Sum(s => (int?)(s.In_Quantity - s.Out_Quantity)) ?? 0
                })
                .ToListAsync(cancellationToken);

            var itemTypeDescriptions = await _context.GetItemTypeDescriptionsAsync(cancellationToken);

            var items = rows.Select(r => new WmsItemListItem(
                    r.Item.Id,
                    r.Item.ItemTypeCode,
                    itemTypeDescriptions.Describe(r.Item.ItemTypeCode),
                    r.Item.ItemCode,
                    r.ItemDescription,
                    r.ImageUrl,
                    r.VariantCount,
                    r.BarcodeCount,
                    r.DefaultBarcode,
                    r.StockQuantity,
                    r.Item.IsActive,
                    r.Item.CreatedDate,
                    r.Item.UpdatedDate))
                .ToList();

            return PagedResult<WmsItemListItem>.Create(items, pageNumber, pageSize, totalCount);
        }

        private IQueryable<WmsItem> ApplyFilters(IQueryable<WmsItem> query, WmsItemListRequest request)
        {
            if (request.ItemTypeCode is { } itemTypeCode)
                query = query.Where(i => i.ItemTypeCode == itemTypeCode);
            if (request.IsActive is { } isActive)
                query = query.Where(i => i.IsActive == isActive);

            var variants = _context.Set<WmsItemVariant>();
            if (!string.IsNullOrWhiteSpace(request.ColorCode))
                query = query.Where(i => variants.Any(v => v.CompanyId == i.CompanyId && v.ItemCode == i.ItemCode && v.ColorCode == request.ColorCode));
            if (!string.IsNullOrWhiteSpace(request.ItemDim1Code))
                query = query.Where(i => variants.Any(v => v.CompanyId == i.CompanyId && v.ItemCode == i.ItemCode && v.ItemDim1Code == request.ItemDim1Code));

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                // Kolon collation'ı büyük/küçük harf duyarsız olduğu için ToLower kullanılmaz (index korunur).
                var term = request.SearchTerm.Trim();
                var descriptions = _context.Set<WmsItemDescription>();
                var barcodes = _context.Set<WmsItemBarcode>();

                query = query.Where(i =>
                    i.ItemCode.Contains(term) ||
                    descriptions.Any(d => d.CompanyId == i.CompanyId && d.ItemCode == i.ItemCode && d.ItemDescription.Contains(term)) ||
                    barcodes.Any(b => b.CompanyId == i.CompanyId && b.ItemCode == i.ItemCode && b.Barcode.Contains(term)));
            }

            return query;
        }

        private IQueryable<WmsItem> ApplySorting(IQueryable<WmsItem> query, WmsItemListRequest request)
        {
            var descending = request.SortDescending;
            var descriptions = _context.Set<WmsItemDescription>();
            var stocks = _context.Set<WmsStock>();

            IOrderedQueryable<WmsItem> ordered = request.SortBy?.Trim().ToLowerInvariant() switch
            {
                "itemcode" => query.OrderByDirection(i => i.ItemCode, descending),
                "itemtypecode" => query.OrderByDirection(i => i.ItemTypeCode, descending),
                "itemdescription" => query.OrderByDirection(i => descriptions
                    .Where(d => d.CompanyId == i.CompanyId && d.ItemCode == i.ItemCode && d.LangCode == Lang)
                    .Select(d => d.ItemDescription)
                    .FirstOrDefault(), descending),
                "stockquantity" => query.OrderByDirection(i => stocks
                    .Where(s => s.CompanyId == i.CompanyId && s.ItemCode == i.ItemCode)
                    .Sum(s => (int?)(s.In_Quantity - s.Out_Quantity)) ?? 0, descending),
                "createddate" => query.OrderByDirection(i => i.CreatedDate, descending),
                "updateddate" => query.OrderByDirection(i => i.UpdatedDate, descending),
                // Sıralama verilmezse en yeni ürün başa gelir.
                _ => query.OrderByDescending(i => i.CreatedDate)
            };

            return ordered.ThenBy(i => i.Id);
        }

        // ══════════════════════════════════════════════════════════════
        // Detay
        // ══════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<WmsItemDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var item = await _context.Set<WmsItem>().AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
            if (item is null)
                throw WmsErrors.WmsItemNotFound;

            var companyId = item.CompanyId;
            var itemCode = item.ItemCode;

            var descriptions = await _context.Set<WmsItemDescription>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.ItemCode == itemCode)
                .OrderBy(d => d.LangCode)
                .ToListAsync(cancellationToken);

            var variants = await _context.Set<WmsItemVariant>().AsNoTracking()
                .Where(v => v.CompanyId == companyId && v.ItemCode == itemCode)
                .OrderBy(v => v.ColorCode)
                .ThenBy(v => v.ItemDim1Code)
                .ToListAsync(cancellationToken);

            var images = await _context.GetImagesAsync(companyId, [itemCode], cancellationToken);

            var barcodes = await _context.Set<WmsItemBarcode>().AsNoTracking()
                .Where(b => b.CompanyId == companyId && b.ItemCode == itemCode)
                .OrderByDescending(b => b.IsDefault)
                .ThenBy(b => b.Barcode)
                .ToListAsync(cancellationToken);

            var notes = await _context.Set<WmsItemNote>().AsNoTracking()
                .Where(n => n.CompanyId == companyId && n.ItemCode == itemCode)
                .OrderBy(n => n.LineNumber)
                .Select(n => new WmsItemNoteDetail(n.LineNumber, n.Note))
                .ToListAsync(cancellationToken);

            var stocks = await GetStocksAsync(item, cancellationToken);
            var shelfStocks = await GetShelfStocksAsync(item, cancellationToken);
            var prices = await GetPricesAsync(item, cancellationToken);
            var attributes = await GetAttributesAsync(item, cancellationToken);
            var orderStats = await GetOrderStatsAsync(item, cancellationToken);
            var recentOrders = await _orderQueryService.GetListAsync(
                new WmsOrderListRequest(companyId, PageSize: RecentOrderCount, ItemCode: itemCode),
                cancellationToken);

            var colorDescriptions = await _context.GetColorDescriptionsAsync(
                companyId, WmsDescriptionLookups.DistinctCodes(variants.Select(v => v.ColorCode)), cancellationToken);
            var itemDim1Descriptions = await _context.GetItemDim1DescriptionsAsync(
                companyId, WmsDescriptionLookups.DistinctCodes(variants.Select(v => v.ItemDim1Code)), cancellationToken);
            var barcodeTypeDescriptions = await _context.GetBarcodeTypeDescriptionsAsync(cancellationToken);
            var itemTypeDescriptions = await _context.GetItemTypeDescriptionsAsync(cancellationToken);
            var userNames = await _context.GetUserNamesAsync(new[] { item.CreatedUserId, item.LastUpdatedUserId }, cancellationToken);

            var localDescription = descriptions.FirstOrDefault(d => string.Equals(d.LangCode, Lang, StringComparison.OrdinalIgnoreCase));

            var card = new WmsItemCardDetail(
                item.Id,
                item.CompanyId,
                item.ItemTypeCode,
                itemTypeDescriptions.Describe(item.ItemTypeCode),
                item.ItemCode,
                localDescription?.ItemDescription,
                localDescription?.LongDescription,
                WmsItemImageLookup.FindCardImageUrl(images),
                stocks.Sum(s => s.Quantity),
                item.IsActive,
                item.CreatedUserId,
                userNames.Describe(item.CreatedUserId),
                item.LastUpdatedUserId,
                userNames.Describe(item.LastUpdatedUserId),
                item.CreatedDate,
                item.UpdatedDate);

            return new WmsItemDetailResponse(
                card,
                descriptions.Select(d => new WmsItemDescriptionDetail(d.LangCode, d.ItemDescription, d.LongDescription)).ToList(),
                variants.Select(v => new WmsItemVariantDetail(
                        v.Id,
                        v.ColorCode,
                        colorDescriptions.Describe(v.ColorCode),
                        v.ItemDim1Code,
                        itemDim1Descriptions.Describe(v.ItemDim1Code),
                        WmsItemImageLookup.FindImageUrl(images, v.ItemCode, v.ColorCode, v.ItemDim1Code),
                        v.UseInternet,
                        v.IsActive,
                        stocks.Where(s => IsSameVariant(s.ColorCode, s.ItemDim1Code, v)).Sum(s => s.Quantity),
                        barcodes.Where(b => IsSameVariant(b.ColorCode, b.ItemDim1Code, v)).Select(b => b.Barcode).ToList()))
                    .ToList(),
                barcodes.Select(b => new WmsItemBarcodeDetail(
                        b.Id,
                        b.Barcode,
                        b.BarcodeTypeCode,
                        barcodeTypeDescriptions.Describe(b.BarcodeTypeCode),
                        b.ColorCode,
                        b.ItemDim1Code,
                        b.Quantity,
                        b.SourceProvider,
                        b.ExternalVariantId,
                        b.IsDefault))
                    .ToList(),
                prices,
                attributes,
                notes,
                stocks,
                shelfStocks,
                orderStats,
                recentOrders.Items);
        }

        /// <summary>Stok SQL'de depo + varyant bazında gruplanır; hareket satırları belleğe alınmaz.</summary>
        private async Task<List<WmsItemStockDetail>> GetStocksAsync(WmsItem item, CancellationToken cancellationToken)
        {
            var groups = await _context.Set<WmsStock>().AsNoTracking()
                .Where(s => s.CompanyId == item.CompanyId && s.ItemCode == item.ItemCode)
                .GroupBy(s => new { s.OfficeCode, s.WarehouseCode, s.ColorCode, s.ItemDim1Code })
                .Select(g => new
                {
                    g.Key.OfficeCode,
                    g.Key.WarehouseCode,
                    g.Key.ColorCode,
                    g.Key.ItemDim1Code,
                    InQuantity = g.Sum(s => s.In_Quantity),
                    OutQuantity = g.Sum(s => s.Out_Quantity)
                })
                .ToListAsync(cancellationToken);

            var warehouseDescriptions = await _context.GetWarehouseDescriptionsAsync(
                item.CompanyId, WmsDescriptionLookups.DistinctCodes(groups.Select(g => g.WarehouseCode)), cancellationToken);

            return groups
                .OrderBy(g => g.WarehouseCode)
                .ThenBy(g => g.ColorCode)
                .ThenBy(g => g.ItemDim1Code)
                .Select(g => new WmsItemStockDetail(
                    g.OfficeCode,
                    g.WarehouseCode,
                    warehouseDescriptions.Describe(g.WarehouseCode),
                    g.ColorCode,
                    g.ItemDim1Code,
                    g.InQuantity,
                    g.OutQuantity,
                    g.InQuantity - g.OutQuantity))
                .ToList();
        }

        private async Task<List<WmsItemShelfStockDetail>> GetShelfStocksAsync(WmsItem item, CancellationToken cancellationToken) =>
            await _context.Set<WmsShelfStock>().AsNoTracking()
                .Where(s => s.CompanyId == item.CompanyId && s.ItemCode == item.ItemCode && s.In_Quantity != s.Out_Quantity)
                .OrderBy(s => s.WarehouseCode)
                .ThenBy(s => s.ShelfCode)
                .Select(s => new WmsItemShelfStockDetail(
                    s.WarehouseCode,
                    s.ShelfCode,
                    s.ColorCode,
                    s.ItemDim1Code,
                    s.BatchCode,
                    s.In_Quantity - s.Out_Quantity,
                    s.LastMovementDate,
                    s.LastCountDate))
                .ToListAsync(cancellationToken);

        /// <summary>Fiyatlar en yeni tarihten eskiye döner; KDV dahil bilgisi fiyat tipi + döviz tanımından gelir.</summary>
        private async Task<List<WmsItemPriceDetail>> GetPricesAsync(WmsItem item, CancellationToken cancellationToken)
        {
            var prices = await _context.Set<WmsItemBasePrice>().AsNoTracking()
                .Where(p => p.CompanyId == item.CompanyId && p.ItemCode == item.ItemCode)
                .OrderBy(p => p.BasePriceCode)
                .ThenByDescending(p => p.PriceDate)
                .ToListAsync(cancellationToken);
            if (prices.Count == 0)
                return new List<WmsItemPriceDetail>();

            var basePriceCodes = WmsDescriptionLookups.DistinctCodes(prices.Select(p => p.BasePriceCode));
            var basePriceDescriptions = await _context.GetBasePriceDescriptionsAsync(basePriceCodes, cancellationToken);
            var basePriceDefinitions = await _context.Set<WmsItemBasePriceDesc>().AsNoTracking()
                .Where(d => basePriceCodes.Contains(d.BasePriceCode))
                .Select(d => new { d.BasePriceCode, d.CurrencyCode, d.IsVatIncluded })
                .ToListAsync(cancellationToken);

            return prices.Select(p => new WmsItemPriceDetail(
                    p.Id,
                    p.BasePriceCode,
                    basePriceDescriptions.Describe(p.BasePriceCode),
                    p.ColorCode,
                    p.ItemDim1Code,
                    p.PriceDate,
                    p.CurrencyCode,
                    p.Price,
                    basePriceDefinitions.FirstOrDefault(d =>
                        string.Equals(d.BasePriceCode, p.BasePriceCode, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(d.CurrencyCode, p.CurrencyCode, StringComparison.OrdinalIgnoreCase))?.IsVatIncluded))
                .ToList();
        }

        private async Task<List<WmsItemAttributeDetail>> GetAttributesAsync(WmsItem item, CancellationToken cancellationToken)
        {
            var assignments = await _context.Set<WmsItemAttributeAssignment>().AsNoTracking()
                .Where(a => a.CompanyId == item.CompanyId && a.ItemCode == item.ItemCode)
                .OrderBy(a => a.AttributeTypeCode)
                .ToListAsync(cancellationToken);
            if (assignments.Count == 0)
                return new List<WmsItemAttributeDetail>();

            var typeCodes = WmsDescriptionLookups.DistinctCodes(assignments.Select(a => a.AttributeTypeCode));
            var typeDescriptions = await _context.Set<WmsItemAttributeTypeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == item.CompanyId && d.LangCode == Lang && typeCodes.Contains(d.AttributeTypeCode))
                .Select(d => new { d.AttributeTypeCode, d.AttributeTypeDescription })
                .ToListAsync(cancellationToken);
            var attributeDescriptions = await _context.Set<WmsItemAttributeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == item.CompanyId && d.LangCode == Lang && typeCodes.Contains(d.AttributeTypeCode))
                .Select(d => new { d.AttributeTypeCode, d.AttributeCode, d.AttributeDescription })
                .ToListAsync(cancellationToken);

            return assignments.Select(a => new WmsItemAttributeDetail(
                    a.AttributeTypeCode,
                    typeDescriptions.FirstOrDefault(d =>
                        string.Equals(d.AttributeTypeCode, a.AttributeTypeCode, StringComparison.OrdinalIgnoreCase))?.AttributeTypeDescription,
                    a.AttributeCode,
                    attributeDescriptions.FirstOrDefault(d =>
                        string.Equals(d.AttributeTypeCode, a.AttributeTypeCode, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(d.AttributeCode, a.AttributeCode, StringComparison.OrdinalIgnoreCase))?.AttributeDescription))
                .ToList();
        }

        private async Task<WmsItemOrderStats> GetOrderStatsAsync(WmsItem item, CancellationToken cancellationToken)
        {
            var itemLines = _context.Set<WmsOrderLine>().AsNoTracking()
                .Where(l => l.CompanyId == item.CompanyId && l.ItemCode == item.ItemCode);

            var quantities = await itemLines
                .GroupBy(l => 1)
                .Select(g => new
                {
                    OrderedQuantity = g.Sum(l => l.Quantity),
                    CancelledQuantity = g.Sum(l => l.CancelQuantity),
                    ReturnedQuantity = g.Sum(l => l.ReturnedQuantity)
                })
                .FirstOrDefaultAsync(cancellationToken);

            var orderCount = await itemLines.Select(l => l.OrderHeaderId).Distinct().CountAsync(cancellationToken);
            var lastOrderDate = await _context.Set<WmsOrder>().AsNoTracking()
                .Where(o => itemLines.Any(l => l.OrderHeaderId == o.Id))
                .MaxAsync(o => (DateOnly?)o.OrderDate, cancellationToken);

            return new WmsItemOrderStats(
                orderCount,
                quantities?.OrderedQuantity ?? 0,
                quantities?.CancelledQuantity ?? 0,
                quantities?.ReturnedQuantity ?? 0,
                lastOrderDate);
        }

        private static bool IsSameVariant(string? colorCode, string? itemDim1Code, WmsItemVariant variant) =>
            WmsDescriptionLookups.SameCode(colorCode, variant.ColorCode)
            && WmsDescriptionLookups.SameCode(itemDim1Code, variant.ItemDim1Code);
    }
}
