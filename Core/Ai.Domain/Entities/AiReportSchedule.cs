using System;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Raporun zamanlanmış maili; bir raporun birden çok zamanlaması olabilir. Saatler Türkiye saatidir, tarihler UTC
    /// saklanır. Tek seferlik zamanlama gönderilince silinir.
    /// </summary>
    public class AiReportSchedule : BaseEntity
    {
        public Guid ReportId { get; set; }

        /// <summary><c>once</c>, <c>daily</c>, <c>weekly</c> ya da <c>monthly</c>.</summary>
        public string Frequency { get; set; } = string.Empty;

        /// <summary>Tek seferlik gönderimin günü (Türkiye).</summary>
        public DateOnly? RunDate { get; set; }

        /// <summary>Haftalık gönderimin günü: 1 pazartesi … 7 pazar.</summary>
        public int? DayOfWeek { get; set; }

        /// <summary>Aylık gönderimin günü (1-31); ayda o gün yoksa ayın son günü.</summary>
        public int? DayOfMonth { get; set; }

        /// <summary>Gönderim saati (Türkiye saati, dakika olarak: 08:30 = 510).</summary>
        public int SendMinute { get; set; }

        /// <summary>Alıcı adresleri, virgülle.</summary>
        public string Recipients { get; set; } = string.Empty;

        public string? Note { get; set; }

        /// <summary>Dönemde kayıt yoksa mail gönderilmez.</summary>
        public bool SkipIfEmpty { get; set; }

        public bool IsActive { get; set; }
        public DateTime NextRunDate { get; set; }

        /// <summary>Sıradaki gönderimin art arda başarısız deneme sayısı.</summary>
        public int FailedAttempts { get; set; }

        public virtual AiReport Report { get; set; } = null!;
    }
}
