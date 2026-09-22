using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.ItemImport
{
    /// <summary>
    /// Sağlayıcıdan bağımsız, WMS'e aktarılacak ürün kartı. Website/pazaryeri adaptörleri kendi modellerini
    /// bu şekle çevirir; <c>IWmsItemImportService</c> yalnızca bu modeli tanır.
    /// </summary>
    /// <param name="ExternalProductId">Sağlayıcıdaki ürün kartı kimliği (Ticimax UrunKartiID).</param>
    /// <param name="ItemCode">Katalogda barkodla eşleşen kayıt yoksa açılacak ürün kodu (model kodu).</param>
    public sealed record WmsItemImportRequest(
        string SourceProvider,
        string ExternalProductId,
        string ItemCode,
        string Name,
        bool IsActive,
        List<WmsImportItemVariant> Variants)
    {
        /// <summary>Mevcut kartın adı, görselleri ve aktifliği sağlayıcı verisiyle güncellensin mi.</summary>
        public bool IsUpdateExisting { get; init; } = true;
    }

    /// <summary>
    /// Ürün kartının bir varyantı (renk + beden). Renk/beden kodu gelmezse addan üretilir ("Lacivert" → LACIVERT).
    /// </summary>
    public sealed record WmsImportItemVariant(
        string? ExternalVariantId,
        List<string> Barcodes,
        string? ColorName,
        string? SizeName,
        bool IsActive)
    {
        public string? ColorCode { get; init; }
        public string? StockCode { get; init; }

        /// <summary>Varyantın görselleri, sağlayıcıdaki sırayla (ilki kapak). WmsItemImages'a yazılır.</summary>
        public List<string> ImageUrls { get; init; } = [];
    }

    /// <summary>Tek ürün kartının aktarım sonucu.</summary>
    public sealed record WmsItemImportResult(
        string SourceProvider,
        string ExternalProductId,
        string? ItemCode,
        bool IsCreated,
        bool IsFailed,
        int VariantCount,
        int CreatedVariantCount,
        int CreatedBarcodeCount,
        string? ErrorMessage,
        List<string> Warnings);

    /// <summary>Sağlayıcıdan çekilip aktarılan ürünlerin toplu sonucu.</summary>
    /// <param name="HasMore">Tarih aralığında <c>MaxItems</c> sınırına ulaşıldı; kalan ürünler için aralık daraltılmalı.</param>
    public sealed record WmsItemImportBatchResult(
        string SourceProvider,
        int FetchedCount,
        int CreatedCount,
        int UpdatedCount,
        int FailedCount,
        bool HasMore,
        List<WmsItemImportResult> Items);

    /// <summary>Tarih filtresinin uygulanacağı ürün alanı.</summary>
    public enum WmsItemSourceDateField
    {
        /// <summary>Son düzenlenme tarihi (değişen ürünler).</summary>
        Modified = 0,

        /// <summary>Eklenme tarihi (yeni ürünler).</summary>
        Created = 1
    }

    /// <summary>Sağlayıcıdan ürün koduna göre ürün çekip aktarma isteği.</summary>
    public sealed record WmsImportItemByProductCodeRequest(
        Guid CompanyId,
        string ProviderCode,
        string ProductCode,
        bool IsUpdateExisting = true);

    /// <summary>Sağlayıcıdan barkoda göre ürün çekip aktarma isteği.</summary>
    public sealed record WmsImportItemByBarcodeRequest(
        Guid CompanyId,
        string ProviderCode,
        string Barcode,
        bool IsUpdateExisting = true);

    /// <summary>
    /// Sağlayıcıdan tarih aralığındaki ürünleri çekip aktarma isteği. <c>MaxItems</c> verilmezse 500,
    /// en fazla 5000 ürün işlenir; sınıra ulaşılırsa sonuçta <c>HasMore</c> döner.
    /// </summary>
    public sealed record WmsImportItemsByDateRangeRequest(
        Guid CompanyId,
        string ProviderCode,
        DateTime StartDate,
        DateTime EndDate,
        WmsItemSourceDateField DateField = WmsItemSourceDateField.Modified,
        int? MaxItems = null,
        bool IsUpdateExisting = true);

    /// <summary>Normalize edilmiş ürün kartını doğrudan aktarma isteği.</summary>
    public sealed record WmsImportItemRequest(
        Guid CompanyId,
        WmsItemImportRequest Item);
}
