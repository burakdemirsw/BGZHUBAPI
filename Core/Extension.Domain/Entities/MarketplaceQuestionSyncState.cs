using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Şirket + pazaryeri (CompanyExtension) bazında soru senkronunun takibi: açık/kapalı, çalışma aralığı,
    /// kaldığı yer, son çalışmanın sonucu. Satır ilk taramada açılır; admin şirket bazında kapatabilir.
    /// </summary>
    public class MarketplaceQuestionSyncState : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid CompanyExtensionId { get; set; }

        public bool IsEnabled { get; set; } = true;
        public int SyncIntervalMinutes { get; set; }

        /// <summary>Bir sonraki taramanın başlayacağı an (pencere başı = bu değer − örtüşme).</summary>
        public DateTime? LastSyncedDate { get; set; }

        public DateTime? LastRunDate { get; set; }
        public DateTime NextRunDate { get; set; }

        /// <summary>1 başarılı, 2 hatalı (<c>MarketplaceQuestionSyncRunStatus</c>).</summary>
        public byte? LastRunStatus { get; set; }

        public string? LastErrorMessage { get; set; }
        public int LastFetchedCount { get; set; }
        public int LastCreatedCount { get; set; }
        public int LastUpdatedCount { get; set; }
        public int ConsecutiveFailureCount { get; set; }

        /// <summary>Taramayı alan örnek bu ana kadar kilitler; birden fazla sunucu aynı şirketi aynı anda taramaz.</summary>
        public DateTime? LockedUntil { get; set; }

        public virtual Company Company { get; set; } = null!;
        public virtual CompanyExtension CompanyExtension { get; set; } = null!;
    }
}
