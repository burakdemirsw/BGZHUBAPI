using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Item
{
    /// <summary>
    /// Ürün listeleme isteği. SearchTerm ürün kodu, açıklama ve barkodda aranır.
    /// Sıralama verilmezse en yeni ürün başa gelir.
    /// SortBy: itemcode, itemdescription, itemtypecode, stockquantity, createddate, updateddate.
    /// </summary>
    public record WmsItemListRequest(
        Guid CompanyId,
        int PageNumber = 1,
        int PageSize = 20,
        string? SearchTerm = null,
        string? SortBy = null,
        bool SortDescending = false,
        byte? ItemTypeCode = null,
        bool? IsActive = null,
        string? ColorCode = null,
        string? ItemDim1Code = null);

    /// <summary>Ürün listesi satırı: kart + TR açıklama + ilk görsel + varyant/barkod sayısı + toplam stok.</summary>
    public record WmsItemListItem(
        Guid Id,
        byte ItemTypeCode,
        string? ItemTypeDescription,
        string ItemCode,
        string? ItemDescription,
        string? ImageUrl,
        int VariantCount,
        int BarcodeCount,
        string? DefaultBarcode,
        int StockQuantity,
        bool IsActive,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>Ürün detayı: kart, açıklamalar, varyantlar, barkodlar, fiyatlar, fotoğraflar, özellikler, notlar, hiyerarşi, benzer ürünler ve yıkama talimatı.</summary>
    public record WmsItemDetailResponse(
        WmsItemCardDetail Card,
        List<WmsItemDescriptionDetail> Descriptions,
        List<WmsItemVariantDetail> Variants,
        List<WmsItemBarcodeDetail> Barcodes,
        List<WmsItemPriceDetail> Prices,
        List<WmsItemImageDetail> Images,
        List<WmsItemAttributeDetail> Attributes,
        List<WmsItemNoteDetail> Notes,
        List<WmsItemHierarchyStep> Hierarchy,
        List<WmsItemSimilarDetail> SimilarItems,
        List<WmsItemTextileCareDetail> TextileCare);

    public record WmsItemCardDetail(
        Guid Id,
        Guid CompanyId,
        byte ItemTypeCode,
        string? ItemTypeDescription,
        string ItemCode,
        string? ItemDescription,
        string? LongDescription,
        string? ImageUrl,
        int StockQuantity,
        bool IsActive,
        byte? ItemDimTypeCode,
        string? ItemDimTypeDescription,
        string? UnitOfMeasureCode1,
        string? ItemTaxGrCode,
        string? ItemTaxGrDescription,
        bool UsePOS,
        bool UseStore,
        bool UseInternet,
        bool UseSerialNumber,
        bool UseBatch,
        int? ProductHierarchyId,
        List<WmsItemCurrentPrice> CurrentPrices,
        Guid CreatedUserId,
        string? CreatedUserName,
        Guid LastUpdatedUserId,
        string? LastUpdatedUserName,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    public record WmsItemDescriptionDetail(
        string LangCode,
        string ItemDescription,
        string? LongDescription);

    /// <summary>Renk/beden varyantı; stok ve barkodlar varyant bazında gruplanmış olarak da döner.</summary>
    public record WmsItemVariantDetail(
        Guid Id,
        string? ColorCode,
        string? ColorDescription,
        string? ItemDim1Code,
        string? ItemDim1Description,
        string? ImageUrl,
        bool UseInternet,
        bool IsActive,
        bool IsSalesOrderClosed,
        bool IsPurchaseOrderClosed,
        int StockQuantity,
        List<string> Barcodes,
        List<WmsItemCurrentPrice> CurrentPrices);

    public record WmsItemBarcodeDetail(
        Guid Id,
        string Barcode,
        string BarcodeTypeCode,
        string? BarcodeTypeDescription,
        string? ColorCode,
        string? ItemDim1Code,
        int Quantity,
        string? SourceProvider,
        string? ExternalVariantId,
        bool IsDefault);

    public record WmsItemPriceDetail(
        Guid Id,
        string BasePriceCode,
        string? BasePriceDescription,
        string? ColorCode,
        string? ItemDim1Code,
        DateOnly PriceDate,
        string CurrencyCode,
        decimal Price,
        bool? IsVatIncluded);

    public record WmsItemAttributeDetail(
        string AttributeTypeCode,
        string? AttributeTypeDescription,
        string AttributeCode,
        string? AttributeDescription);

    public record WmsItemNoteDetail(Guid Id, int LineNumber, string Note);

    /// <summary>Varyantın (ya da ürünün) bugün geçerli fiyatı: en yeni tarihli kayıt. IsInherited: varyanta özel fiyat yok, ürünün genel fiyatı.</summary>
    public record WmsItemCurrentPrice(
        string BasePriceCode,
        string? BasePriceDescription,
        decimal Price,
        string CurrencyCode,
        DateOnly PriceDate,
        bool IsInherited);

    /// <summary>Ürün görseli. Renk / beden boşsa genel görseldir; SourceProvider doluysa siteden gelmiştir (site değişince yenilenir).</summary>
    public record WmsItemImageDetail(
        Guid Id,
        string? ColorCode,
        string? ColorDescription,
        string? ItemDim1Code,
        string? ItemDim1Description,
        int SortOrder,
        string ImageUrl,
        bool IsDefault,
        string? SourceProvider);

    /// <summary>Ürünün hiyerarşi dalındaki bir seviye (1 Kadın > 2 Üst Giyim > 3 Triko).</summary>
    public record WmsItemHierarchyStep(int LevelNumber, string LevelName, int Code, string? Description);

    /// <summary>Benzer ürün. ItemId boşsa benzer ürünün kartı silinmiştir. IsMutual: öbür üründe de bu ürün aynı tiple kayıtlı.</summary>
    public record WmsItemSimilarDetail(
        Guid Id,
        Guid? ItemId,
        string SimilarItemCode,
        string? ItemDescription,
        string? ImageUrl,
        string SimilarityTypeCode,
        string? SimilarityTypeDescription,
        bool IsMutual);

    /// <summary>
    /// Yıkama talimatındaki bir sembol (grup başına tek). ColorCode boşsa bütün renklerin talimatıdır. Sembolün resmi ekranda
    /// sembol listesinden (item-definitions/textile-care-symbols) okunur.
    /// </summary>
    public record WmsItemTextileCareDetail(
        Guid Id,
        string? ColorCode,
        string? ColorDescription,
        string CountryCode,
        byte TextileCareSymbolGrCode,
        string? TextileCareSymbolGrDescription,
        short TextileCareSymbolCode,
        string? TextileCareSymbolDescription);
}
