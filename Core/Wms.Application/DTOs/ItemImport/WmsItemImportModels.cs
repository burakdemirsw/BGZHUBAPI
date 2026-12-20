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

        /// <summary>Sitede müşterinin ödediği fiyat (indirim varsa indirimli), KDV dahil. SATIS fiyat tipine yazılır.</summary>
        public decimal? SalePrice { get; init; }

        /// <summary>Sitedeki indirimsiz fiyat, KDV dahil. LISTE fiyat tipine yazılır.</summary>
        public decimal? ListPrice { get; init; }

        /// <summary>Fiyatın para birimi (TRY, USD...); boşsa fiyat tipinin para birimi kullanılır.</summary>
        public string? CurrencyCode { get; init; }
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

    /// <summary>Sağlayıcıdan sitedeki ürün numarasına göre (Ticimax ürün kartı, ikas ürün kimliği) ürün çekip aktarma isteği.</summary>
    public sealed record WmsImportItemByProductIdRequest(
        Guid CompanyId,
        string ProviderCode,
        string ProductId,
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

    /// <summary>Mağazanın bütün ürün kartlarını <c>StartPage</c>'den başlayarak aktarma isteği (ilk aktarım; parça parça sürer).</summary>
    /// <param name="Until">Bu ana (UTC) kadar eklenmiş kartlar; parçalar arasında değişmez.</param>
    /// <param name="MaxItems">Bu kadar kart okununca durulur; başlanan sayfa bitirilir.</param>
    public sealed record WmsImportItemCatalogRequest(
        Guid CompanyId,
        string ProviderCode,
        DateTime Until,
        int StartPage,
        int MaxItems);

    /// <param name="NextPage">Devam edilecek sayfa; bütün ürünler okunduysa <c>null</c>.</param>
    public sealed record WmsItemCatalogImportResult(WmsItemImportBatchResult Batch, int? NextPage);

    /// <summary>Aralıkta (UTC) eklenen ya da değişen ürün kartlarını aktarma isteği.</summary>
    public sealed record WmsImportChangedItemsRequest(
        Guid CompanyId,
        string ProviderCode,
        DateTime StartDate,
        DateTime EndDate,
        int MaxItems);

    /// <summary>Normalize edilmiş ürün kartını doğrudan aktarma isteği.</summary>
    public sealed record WmsImportItemRequest(
        Guid CompanyId,
        WmsItemImportRequest Item);
}
