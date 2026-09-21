using System;
using System.Collections.Generic;
using Wms.Application.DTOs.Order;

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

    /// <summary>Ürün detayı: kart, açıklamalar, varyantlar, barkodlar, fiyatlar, öznitelikler, notlar, stok ve son siparişler.</summary>
    public record WmsItemDetailResponse(
        WmsItemCardDetail Card,
        List<WmsItemDescriptionDetail> Descriptions,
        List<WmsItemVariantDetail> Variants,
        List<WmsItemBarcodeDetail> Barcodes,
        List<WmsItemPriceDetail> Prices,
        List<WmsItemAttributeDetail> Attributes,
        List<WmsItemNoteDetail> Notes,
        List<WmsItemStockDetail> Stocks,
        List<WmsItemShelfStockDetail> ShelfStocks,
        WmsItemOrderStats OrderStats,
        List<WmsOrderListItem> RecentOrders);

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
        int StockQuantity,
        List<string> Barcodes);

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

    public record WmsItemNoteDetail(int LineNumber, string Note);

    /// <summary>Depo + varyant bazında stok (WmsStock hareketlerinin giriş − çıkış toplamı).</summary>
    public record WmsItemStockDetail(
        string OfficeCode,
        string WarehouseCode,
        string? WarehouseDescription,
        string? ColorCode,
        string? ItemDim1Code,
        int InQuantity,
        int OutQuantity,
        int Quantity);

    /// <summary>Raf bazında stok; yalnızca bakiyesi sıfır olmayan raflar döner.</summary>
    public record WmsItemShelfStockDetail(
        string WarehouseCode,
        string ShelfCode,
        string? ColorCode,
        string? ItemDim1Code,
        string? BatchCode,
        int Quantity,
        DateTime? LastMovementDate,
        DateTime? LastCountDate);

    /// <summary>Ürünün geçtiği sipariş satırlarının özeti (iptal siparişler dahil adetler ayrı gösterilir).</summary>
    public record WmsItemOrderStats(
        int OrderCount,
        int OrderedQuantity,
        int CancelledQuantity,
        int ReturnedQuantity,
        DateOnly? LastOrderDate);
}
