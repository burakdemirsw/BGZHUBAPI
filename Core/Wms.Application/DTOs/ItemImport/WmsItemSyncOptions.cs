namespace Wms.Application.DTOs.ItemImport
{
    /// <summary>
    /// Arka plan ürün senkronu ayarları (appsettings.json → "WmsItemSync"). Enabled ve IntervalMinutes iş dbo.BackgroundJobs'ta
    /// (WMS_ITEM_SYNC) ilk kez açılırken yazılır, sonrasında iş satırından yönetilir; öteki alanlar aynı adla
    /// dbo.BackgroundJobSettings'ten okunur.
    /// </summary>
    public sealed class WmsItemSyncOptions
    {
        public const string SectionName = "WmsItemSync";

        /// <summary>Arka plan görevi çalışsın mı (ilk değer; sonrası BackgroundJobs.IsEnabled). Varsayılanı kapalı.</summary>
        public bool Enabled { get; set; } = false;

        /// <summary>Mağaza başına iki tarama arasındaki en kısa süre (dakika).</summary>
        public int IntervalMinutes { get; set; } = 15;

        /// <summary>Daha önce hiç taranmamış mağazada geriye dönük kaç gün taranacağı.</summary>
        public int InitialLookbackDays { get; set; } = 30;

        /// <summary>Son tarama tarihinden geriye tekrar bakılan süre (dakika); sitenin geç yazdığı değişiklikler yakalanır.</summary>
        public int OverlapMinutes { get; set; } = 60;

        /// <summary>Bir taramada mağaza başına aktarılan en fazla ürün kartı (en çok 5000).</summary>
        public int MaxItemsPerRun { get; set; } = 2000;
    }
}
