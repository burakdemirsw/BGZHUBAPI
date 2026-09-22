using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Zamanlanmış arka plan işi (pazaryeri soru senkronu, WMS sipariş senkronu ...). İşin açık/kapalı durumu,
    /// çalışma aralığı ve paralelliği bu satırdan yönetilir; değişiklik uygulama yeniden başlatılmadan yansır.
    /// Satır işin ilk çalışmasında appsettings değerleriyle açılır, sonrasında kaynak bu tablodur.
    /// </summary>
    public class BackgroundJob : BaseEntity
    {
        /// <summary>İşin kodu (kodda <c>BackgroundJobCodes</c>); UNIQUE.</summary>
        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        public bool IsEnabled { get; set; }

        /// <summary>İki çalışma arasındaki süre (saniye).</summary>
        public int IntervalSeconds { get; set; }

        /// <summary>İşin aynı anda işlediği hedef sayısı (ör. paralel taranan şirket); null = işin varsayılanı.</summary>
        public int? MaxParallelism { get; set; }

        /// <summary>Çalışmayı alan örneğin kilidi bu süre sonunda düşer (çöken örnek işi kilitli bırakmaz).</summary>
        public int LockTimeoutSeconds { get; set; }

        public DateTime NextRunDate { get; set; }
        public DateTime? LockedUntil { get; set; }

        /// <summary>Kilidi tutan örnek (makine:process).</summary>
        public string? LockedBy { get; set; }

        public DateTime? LastRunStartDate { get; set; }
        public DateTime? LastRunEndDate { get; set; }

        /// <summary>1 çalışıyor, 2 başarılı, 3 hatalı (<c>BackgroundJobRunStatus</c>).</summary>
        public byte? LastRunStatus { get; set; }

        public string? LastErrorMessage { get; set; }
        public long? LastDurationMs { get; set; }
        public int? LastProcessedCount { get; set; }
        public int SortOrder { get; set; }

        public virtual ICollection<BackgroundJobSettingDefinition> SettingDefinitions { get; set; } = [];
    }
}
