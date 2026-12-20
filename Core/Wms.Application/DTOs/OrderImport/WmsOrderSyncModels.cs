using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.OrderImport
{
    /// <summary>
    /// Bir şirketin sağlayıcılarından sipariş çekme isteği. ProviderCode boşsa şirketin aktif
    /// tüm pazaryeri/website extension'ları taranır. Tarih verilmezse WmsSyncStates'teki kaldığı yerden devam eder.
    /// </summary>
    public sealed record WmsOrderSyncRequest(
        Guid CompanyId,
        string? ProviderCode = null,
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        int? MaxOrders = null);

    /// <summary>Tek sağlayıcı + tek mağaza (CompanyExtension) için çekme sonucu.</summary>
    public sealed record WmsOrderSyncResult(
        Guid CompanyId,
        string SourceProvider,
        Guid CompanyExtensionId,
        DateTime WindowStart,
        DateTime WindowEnd,
        int FetchedCount,
        int CreatedCount,
        int UpdatedCount,
        int SkippedCount,
        int FailedCount,
        List<string> Errors,
        List<string> Warnings);

    /// <summary>Tek bir siparişi sağlayıcıdan numarasıyla çekip aktarma isteği.</summary>
    public sealed record WmsImportOrderByNumberRequest(
        Guid CompanyId,
        string ProviderCode,
        string OrderNumber);

    /// <summary>Normalize edilmiş siparişi (webhook / manuel) doğrudan aktarma isteği.</summary>
    public sealed record WmsImportOrderRequest(
        Guid CompanyId,
        WmsOrderImportRequest Order);

    /// <summary>
    /// Sitenin sipariş bildiriminden (webhook) gelen sipariş: bildirim yalnız hangi siparişin değiştiğini söyler, sipariş
    /// siteden okunup aktarılır. <c>CompanyExtensionId</c> bildirimi gönderen mağaza, <c>OrderKey</c> siparişin sitedeki kimliği
    /// ya da numarasıdır (adaptör ikisini de tanır).
    /// </summary>
    public sealed record WmsWebhookOrderRequest(
        Guid CompanyId,
        Guid CompanyExtensionId,
        string ProviderCode,
        string OrderKey);

    public sealed record WmsSyncStateResponse(
        Guid Id,
        Guid CompanyId,
        string SourceProvider,
        Guid CompanyExtensionId,
        byte EntityType,
        DateTime? LastSyncedDate,
        string? SyncCursor,
        DateTime? LastRunDate,
        byte? LastRunStatus,
        string? LastErrorMessage,
        bool IsEnabled);

    public sealed record UpdateWmsSyncStateRequest(bool IsEnabled);

    /// <summary>
    /// Arka plan sipariş senkronizasyonu ayarları. appsettings.json → "WmsOrderSync".
    /// Enabled ve IntervalMinutes iş dbo.BackgroundJobs'ta (WMS_ORDER_SYNC) ilk kez açılırken yazılır, sonrasında
    /// iş satırından yönetilir. Senkron penceresi ayarları aynı adla dbo.BackgroundJobSettings'e yazılır ve oradan okunur;
    /// diğer alanlar için de aynı adla ayar satırı eklenirse appsettings değerinin yerine geçer.
    /// </summary>
    public sealed class WmsOrderSyncOptions
    {
        public const string SectionName = "WmsOrderSync";

        /// <summary>Arka plan görevi çalışsın mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// İki tarama arasındaki bekleme (dakika). İşin ilk aralığı olarak BackgroundJobs.IntervalSeconds'a yazılır;
        /// mağaza bazında iki tarama arasındaki en kısa süre olarak da BackgroundJobSettings'ten okunur.
        /// </summary>
        public int IntervalMinutes { get; set; } = 10;

        /// <summary>Daha önce hiç çekilmemiş mağazada geriye dönük kaç gün taranacağı.</summary>
        public int InitialLookbackDays { get; set; } = 3;

        /// <summary>
        /// Son senkron tarihinden ne kadar geriye tekrar bakılacağı (dakika). Sağlayıcı listeleri
        /// sipariş tarihine göre filtrelendiğinden durum değişiklikleri bu pencere içinde yakalanır.
        /// </summary>
        public int OverlapMinutes { get; set; } = 4320;

        /// <summary>Bir taramada mağaza başına aktarılacak en fazla sipariş (0 = sınırsız).</summary>
        public int MaxOrdersPerRun { get; set; } = 2000;

        /// <summary>Sağlayıcı satır bazında KDV oranı vermediğinde kullanılacak oran (%).</summary>
        public decimal DefaultVatRate { get; set; } = 20m;

        /// <summary>Kargo ücreti satırı için KDV oranı (%).</summary>
        public decimal ShippingFeeVatRate { get; set; } = 20m;

        /// <summary>
        /// Adreste ülke kodu gelmediğinde kullanılacak kod (WmsCountry). Kod tablolarında yoksa
        /// aktarım sırasında açılır.
        /// </summary>
        public string DefaultCountryCode { get; set; } = "TR";

        /// <summary>
        /// Aktarılan siparişin süreç kodu (WmsProcess). Sipariş numarası da bu kodu taşır:
        /// <c>1-{ProcessCode}-{sıra}</c>. Pazaryeri/website siparişi perakende sonra teslimdir (RSD).
        /// </summary>
        public string DefaultProcessCode { get; set; } = "RSD";

        /// <summary>Aktarılan siparişin türü (WmsOrderType): 1 Alınan sipariş.</summary>
        public byte DefaultOrderTypeCode { get; set; } = 1;
    }
}
