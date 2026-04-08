using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// CompanyId bazında feed senkronizasyon işlemlerinin takibi.
    /// Aktif güncelleme taleplerinin durumu ve ilerleme oranı bu entity üzerinden izlenir.
    /// </summary>
    public class FeedSyncJob : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>
        /// Integration tablosu ID (sorgu ve referans için).
        /// </summary>
        public Guid? IntegrationId { get; set; }

        /// <summary>
        /// IntegrationUsers tablosu ID (Product FK için, SyncFeedAsync'e geçirilir).
        /// </summary>
        public Guid? IntegrationUserId { get; set; }

        public string FeedUrl { get; set; } = null!;

        /// <summary>
        /// Pending, Running, Completed, Failed
        /// </summary>
        public string Status { get; set; } = "Pending";

        /// <summary>
        /// İlerleme yüzdesi (0-100).
        /// </summary>
        public float ProgressPercent { get; set; }

        /// <summary>
        /// Feed'deki toplam ürün sayısı.
        /// </summary>
        public int TotalInFeed { get; set; }

        /// <summary>
        /// İşlenen ürün sayısı (sync).
        /// </summary>
        public int ProcessedCount { get; set; }

        /// <summary>
        /// Indexlenen ürün sayısı (embedding).
        /// </summary>
        public int IndexedCount { get; set; }

        /// <summary>
        /// Yeni eklenen ürün sayısı.
        /// </summary>
        public int NewProductCount { get; set; }

        /// <summary>
        /// Güncellenen ürün sayısı.
        /// </summary>
        public int UpdatedProductCount { get; set; }

        /// <summary>
        /// Hata sayısı.
        /// </summary>
        public int ErrorCount { get; set; }

        /// <summary>
        /// Hata mesajları (JSON array).
        /// </summary>
        public string? ErrorMessages { get; set; }

        /// <summary>
        /// İşlem başlama zamanı.
        /// </summary>
        public DateTime? StartedAt { get; set; }

        /// <summary>
        /// İşlem tamamlanma zamanı.
        /// </summary>
        public DateTime? CompletedAt { get; set; }

        // Navigation properties
        public Company? Company { get; set; }
    }
}
