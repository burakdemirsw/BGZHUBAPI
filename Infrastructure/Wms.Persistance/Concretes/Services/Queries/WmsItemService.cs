using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Concretes.Services.Items;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Ürün liste/detay ekranlarının okuma servisi. Ürün kartı ItemCode ile açıklama, varyant, barkod, fiyat, görsel,
    /// öznitelik, not, hiyerarşi ve benzer ürün tablolarına bağlandığı için <see cref="WmsDbContext"/> üzerinden salt okunur
    /// sorgu yapar; kayıt yazmaz. Stok, WmsStock hareketlerinin giriş − çıkış toplamıdır (detayda depo kırılımı ve siparişler yoktur).
    /// </summary>
    public sealed class WmsItemService : IWmsItemService
    {
        private const string Lang = WmsDefaults.LangCode;

        private readonly WmsDbContext _context;

        public WmsItemService(WmsDbContext context)
        {
            _context = context;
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

            var imageEntities = await _context.Set<WmsItemImage>().AsNoTracking()
                .Where(m => m.CompanyId == companyId && m.ItemCode == itemCode && m.IsActive)
                .OrderBy(m => m.ColorCode)
                .ThenBy(m => m.ItemDim1Code)
                .ThenBy(m => m.BatchCode)
                .ThenBy(m => m.SortOrder)
                .ToListAsync(cancellationToken);
            var images = imageEntities
                .Select(m => new WmsItemImageRow(m.ItemCode, m.ColorCode, m.ItemDim1Code, m.BatchCode, m.SortOrder, m.IsDefault, m.ImageUrl))
                .ToList();

            var barcodes = await _context.Set<WmsItemBarcode>().AsNoTracking()
                .Where(b => b.CompanyId == companyId && b.ItemCode == itemCode)
                .OrderByDescending(b => b.IsDefault)
                .ThenBy(b => b.Barcode)
                .ToListAsync(cancellationToken);

            var notes = await _context.Set<WmsItemNote>().AsNoTracking()
                .Where(n => n.CompanyId == companyId && n.ItemCode == itemCode)
                .OrderBy(n => n.LineNumber)
                .Select(n => new WmsItemNoteDetail(n.Id, n.LineNumber, n.Note))
                .ToListAsync(cancellationToken);

            var stocks = await GetVariantStocksAsync(item, cancellationToken);
            var prices = await GetPricesAsync(item, cancellationToken);
            var attributes = await GetAttributesAsync(item, cancellationToken);
            var hierarchy = await GetHierarchyAsync(item, cancellationToken);
            var similarItems = await GetSimilarItemsAsync(item, cancellationToken);
            var textileCareRows = await _context.Set<WmsItemTextileCareSymbol>().AsNoTracking()
                .Where(t => t.CompanyId == companyId && t.ItemCode == itemCode)
                .OrderBy(t => t.CountryCode)
                .ThenBy(t => t.ColorCode)
                .ThenBy(t => t.TextileCareSymbolGrCode)
                .ToListAsync(cancellationToken);

            var colorDescriptions = await _context.GetColorDescriptionsAsync(
                companyId,
                WmsDescriptionLookups.DistinctCodes(variants.Select(v => v.ColorCode)
                    .Concat(imageEntities.Select(m => m.ColorCode))
                    .Concat(textileCareRows.Select(t => t.ColorCode))),
                cancellationToken);
            var itemDim1Descriptions = await _context.GetItemDim1DescriptionsAsync(
                companyId, WmsDescriptionLookups.DistinctCodes(variants.Select(v => v.ItemDim1Code).Concat(imageEntities.Select(m => m.ItemDim1Code))), cancellationToken);
            var barcodeTypeDescriptions = await _context.GetBarcodeTypeDescriptionsAsync(cancellationToken);
            var itemTypeDescriptions = await _context.GetItemTypeDescriptionsAsync(cancellationToken);
            var userNames = await _context.GetUserNamesAsync(new[] { item.CreatedUserId, item.LastUpdatedUserId }, cancellationToken);

            var dimTypeDescription = item.ItemDimTypeCode is { } dimType
                ? await _context.Set<WmsItemDimTypeDesc>().AsNoTracking()
                    .Where(d => d.ItemDimTypeCode == dimType && d.LangCode == Lang)
                    .Select(d => d.ItemDimTypeDescription)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;
            var taxGroupDescription = item.ItemTaxGrCode is { } taxGroup
                ? await _context.Set<WmsItemTaxGrDesc>().AsNoTracking()
                    .Where(d => d.CompanyId == companyId && d.ItemTaxGrCode == taxGroup && d.LangCode == Lang)
                    .Select(d => d.ItemTaxGrDescription)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;

            var today = DateOnly.FromDateTime(WmsTime.UtcToTurkey(DateTime.UtcNow));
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
                item.ItemDimTypeCode,
                dimTypeDescription,
                item.UnitOfMeasureCode1,
                item.ItemTaxGrCode,
                taxGroupDescription,
                item.UsePOS,
                item.UseStore,
                item.UseInternet,
                item.UseSerialNumber,
                item.UseBatch,
                item.ProductHierarchyId,
                CurrentPrices(prices, null, null, today),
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
                        v.IsSalesOrderClosed,
                        v.IsPurchaseOrderClosed,
                        stocks.Where(s => IsSameVariant(s.ColorCode, s.ItemDim1Code, v)).Sum(s => s.Quantity),
                        barcodes.Where(b => IsSameVariant(b.ColorCode, b.ItemDim1Code, v)).Select(b => b.Barcode).ToList(),
                        CurrentPrices(prices, v.ColorCode, v.ItemDim1Code, today)))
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
                imageEntities.Select(m => new WmsItemImageDetail(
                        m.Id,
                        m.ColorCode,
                        colorDescriptions.Describe(m.ColorCode),
                        m.ItemDim1Code,
                        itemDim1Descriptions.Describe(m.ItemDim1Code),
                        m.SortOrder,
                        m.ImageUrl,
                        m.IsDefault,
                        m.SourceProvider))
                    .ToList(),
                attributes,
                notes,
                hierarchy,
                similarItems,
                await GetTextileCareAsync(textileCareRows, colorDescriptions, cancellationToken));
        }

        /// <summary>Yıkama talimatının sembolleri, grup ve sembol adlarıyla (resimler sembol listesindedir).</summary>
        private async Task<List<WmsItemTextileCareDetail>> GetTextileCareAsync(
            List<WmsItemTextileCareSymbol> rows, IReadOnlyDictionary<string, string> colorDescriptions, CancellationToken cancellationToken)
        {
            if (rows.Count == 0)
                return [];

            var groupCodes = rows.Select(r => r.TextileCareSymbolGrCode).Distinct().ToList();
            var groupNames = await _context.Set<WmsTextileCareSymbolGrDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && groupCodes.Contains(d.TextileCareSymbolGrCode))
                .ToDictionaryAsync(d => d.TextileCareSymbolGrCode, d => d.TextileCareSymbolGrDescription, cancellationToken);
            var symbolNames = (await _context.Set<WmsTextileCareSymbolDesc>().AsNoTracking()
                    .Where(d => d.LangCode == Lang && groupCodes.Contains(d.TextileCareSymbolGrCode))
                    .Select(d => new { d.TextileCareSymbolGrCode, d.TextileCareSymbolCode, d.TextileCareSymbolDescription })
                    .ToListAsync(cancellationToken))
                .ToDictionary(d => (d.TextileCareSymbolGrCode, d.TextileCareSymbolCode), d => d.TextileCareSymbolDescription);

            return rows.Select(r => new WmsItemTextileCareDetail(
                    r.Id,
                    r.ColorCode,
                    colorDescriptions.Describe(r.ColorCode),
                    r.CountryCode,
                    r.TextileCareSymbolGrCode,
                    groupNames.GetValueOrDefault(r.TextileCareSymbolGrCode),
                    r.TextileCareSymbolCode,
                    symbolNames.GetValueOrDefault((r.TextileCareSymbolGrCode, r.TextileCareSymbolCode))))
                .ToList();
        }

        private sealed record VariantStock(string? ColorCode, string? ItemDim1Code, int Quantity);

        /// <summary>Stok SQL'de varyant bazında toplanır (depo kırılımı ekranda gösterilmez); hareket satırları belleğe alınmaz.</summary>
        private async Task<List<VariantStock>> GetVariantStocksAsync(WmsItem item, CancellationToken cancellationToken) =>
            (await _context.Set<WmsStock>().AsNoTracking()
                .Where(s => s.CompanyId == item.CompanyId && s.ItemCode == item.ItemCode)
                .GroupBy(s => new { s.ColorCode, s.ItemDim1Code })
                .Select(g => new { g.Key.ColorCode, g.Key.ItemDim1Code, Quantity = g.Sum(s => s.In_Quantity - s.Out_Quantity) })
                .ToListAsync(cancellationToken))
            .Select(g => new VariantStock(g.ColorCode, g.ItemDim1Code, g.Quantity))
            .ToList();

        /// <summary>Fiyatlar en yeni tarihten eskiye döner; KDV dahil bilgisi fiyat tipi + döviz tanımından gelir.</summary>
        private async Task<List<WmsItemPriceDetail>> GetPricesAsync(WmsItem item, CancellationToken cancellationToken)
        {
            var prices = await _context.Set<WmsItemBasePrice>().AsNoTracking()
                .Where(p => p.CompanyId == item.CompanyId && p.ItemCode == item.ItemCode)
                .OrderBy(p => p.BasePriceCode)
                .ThenByDescending(p => p.PriceDate)
                .ThenBy(p => p.ColorCode)
                .ThenBy(p => p.ItemDim1Code)
                .ToListAsync(cancellationToken);
            if (prices.Count == 0)
                return new List<WmsItemPriceDetail>();

            var basePriceCodes = WmsDescriptionLookups.DistinctCodes(prices.Select(p => p.BasePriceCode));
            var basePriceDescriptions = await _context.GetBasePriceDescriptionsAsync(basePriceCodes, cancellationToken);
            var basePriceDefinitions = await _context.Set<WmsBasePrice>().AsNoTracking()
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
                        string.Equals(d.BasePriceCode, p.BasePriceCode, StringComparison.OrdinalIgnoreCase))?.IsVatIncluded))
                .ToList();
        }

        /// <summary>
        /// Varyantın (renk ve beden boşsa ürünün) bugün geçerli fiyatları, fiyat tipi başına: bugünden ileri olmayan en yeni tarihli satır. Önce
        /// varyantın kendi satırı, yoksa rengin geneli (beden boş), yoksa ürünün geneli; varyanta özel değilse IsInherited.
        /// </summary>
        private static List<WmsItemCurrentPrice> CurrentPrices(List<WmsItemPriceDetail> prices, string? colorCode, string? itemDim1Code, DateOnly today)
        {
            WmsItemPriceDetail? Latest(IEnumerable<WmsItemPriceDetail> rows) =>
                rows.Where(p => p.PriceDate <= today).OrderByDescending(p => p.PriceDate).FirstOrDefault();

            return prices
                .GroupBy(p => p.BasePriceCode, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var exact = Latest(group.Where(p => WmsDescriptionLookups.SameCode(p.ColorCode, colorCode) && WmsDescriptionLookups.SameCode(p.ItemDim1Code, itemDim1Code)));
                    var colorLevel = colorCode is not null && itemDim1Code is not null
                        ? Latest(group.Where(p => WmsDescriptionLookups.SameCode(p.ColorCode, colorCode) && p.ItemDim1Code is null))
                        : null;
                    var itemLevel = colorCode is not null || itemDim1Code is not null
                        ? Latest(group.Where(p => p.ColorCode is null && p.ItemDim1Code is null))
                        : null;
                    var chosen = exact ?? colorLevel ?? itemLevel;
                    return chosen is null
                        ? null
                        : new WmsItemCurrentPrice(chosen.BasePriceCode, chosen.BasePriceDescription, chosen.Price, chosen.CurrencyCode, chosen.PriceDate, exact is null);
                })
                .OfType<WmsItemCurrentPrice>()
                .OrderBy(p => p.BasePriceCode)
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

        /// <summary>Ürünün hiyerarşi dalı seviye seviye (1 Kadın → 2 Üst Giyim → 3 Triko); dalı yoksa boş.</summary>
        private async Task<List<WmsItemHierarchyStep>> GetHierarchyAsync(WmsItem item, CancellationToken cancellationToken)
        {
            if (item.ProductHierarchyId is not { } hierarchyId)
                return [];

            var branch = await _context.Set<WmsProductHierarchy>().AsNoTracking()
                .FirstOrDefaultAsync(h => h.CompanyId == item.CompanyId && h.ProductHierarchyId == hierarchyId, cancellationToken);
            if (branch is null)
                return [];

            var codes = WmsItemHierarchy.GetCodes(branch);
            var usedCodes = codes.OfType<int>().ToList();
            var levelNames = await WmsItemHierarchy.GetLevelNamesAsync(_context, item.CompanyId, cancellationToken);
            var valueNames = await _context.Set<WmsProductHierarchyLevelDesc>().AsNoTracking()
                .Where(d => d.CompanyId == item.CompanyId && d.LangCode == Lang && usedCodes.Contains(d.ProductHierarchyLevelCode))
                .ToDictionaryAsync(d => d.ProductHierarchyLevelCode, d => d.ProductHierarchyLevelDescription, cancellationToken);

            return codes
                .Select((code, index) => (Code: code, Level: index + 1))
                .Where(x => x.Code is not null)
                .Select(x => new WmsItemHierarchyStep(x.Level, WmsItemHierarchy.LevelLabel(levelNames, x.Level), x.Code!.Value, valueNames.GetValueOrDefault(x.Code.Value)))
                .ToList();
        }

        /// <summary>Benzer ürünler; benzer ürünün kartı silinmişse ItemId boş döner. Öbür üründe aynı tiple karşılığı varsa IsMutual.</summary>
        private async Task<List<WmsItemSimilarDetail>> GetSimilarItemsAsync(WmsItem item, CancellationToken cancellationToken)
        {
            var links = await _context.Set<WmsItemSimilarity>().AsNoTracking()
                .Where(s => s.CompanyId == item.CompanyId && s.ItemCode == item.ItemCode)
                .OrderBy(s => s.SortOrder)
                .ToListAsync(cancellationToken);
            if (links.Count == 0)
                return [];

            var codes = WmsDescriptionLookups.DistinctCodes(links.Select(l => l.SimilarItemCode));
            var items = await _context.Set<WmsItem>().AsNoTracking()
                .Where(i => i.CompanyId == item.CompanyId && codes.Contains(i.ItemCode))
                .Select(i => new { i.Id, i.ItemCode })
                .ToListAsync(cancellationToken);
            var names = await _context.Set<WmsItemDescription>().AsNoTracking()
                .Where(d => d.CompanyId == item.CompanyId && d.LangCode == Lang && codes.Contains(d.ItemCode))
                .Select(d => new { d.ItemCode, d.ItemDescription })
                .ToListAsync(cancellationToken);
            var images = await _context.GetImagesAsync(item.CompanyId, codes, cancellationToken);
            var reverse = await _context.Set<WmsItemSimilarity>().AsNoTracking()
                .Where(s => s.CompanyId == item.CompanyId && s.SimilarItemCode == item.ItemCode && codes.Contains(s.ItemCode))
                .Select(s => new { s.ItemCode, s.SimilarityTypeCode })
                .ToListAsync(cancellationToken);
            var typeNames = await _context.Set<WmsItemSimilarityType>().AsNoTracking()
                .Where(t => t.CompanyId == item.CompanyId)
                .ToDictionaryAsync(t => t.SimilarityTypeCode, t => t.SimilarityTypeDescription, StringComparer.OrdinalIgnoreCase, cancellationToken);

            return links.Select(l => new WmsItemSimilarDetail(
                    l.Id,
                    items.Where(i => WmsDescriptionLookups.SameCode(i.ItemCode, l.SimilarItemCode)).Select(i => (Guid?)i.Id).FirstOrDefault(),
                    l.SimilarItemCode,
                    names.Where(n => WmsDescriptionLookups.SameCode(n.ItemCode, l.SimilarItemCode)).Select(n => n.ItemDescription).FirstOrDefault(),
                    WmsItemImageLookup.FindCardImageUrl(images.Where(m => WmsDescriptionLookups.SameCode(m.ItemCode, l.SimilarItemCode))),
                    l.SimilarityTypeCode,
                    typeNames.GetValueOrDefault(l.SimilarityTypeCode),
                    reverse.Any(r => WmsDescriptionLookups.SameCode(r.ItemCode, l.SimilarItemCode)
                        && WmsDescriptionLookups.SameCode(r.SimilarityTypeCode, l.SimilarityTypeCode))))
                .ToList();
        }

        private static bool IsSameVariant(string? colorCode, string? itemDim1Code, WmsItemVariant variant) =>
            WmsDescriptionLookups.SameCode(colorCode, variant.ColorCode)
            && WmsDescriptionLookups.SameCode(itemDim1Code, variant.ItemDim1Code);
    }
}
