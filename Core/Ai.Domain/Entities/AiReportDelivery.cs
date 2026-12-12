using System;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Rapor mailinin gönderim kaydı. Raporun içeriği saklanmaz. Rapor silinse de kalır (FK yoktur): şirketin günlük mail
    /// sınırı bu kayıtlardan sayılır.
    /// </summary>
    public class AiReportDelivery : BaseEntity
    {
        public Guid ReportId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid UserId { get; set; }

        /// <summary>Zamanlanmış gönderim; değilse kullanıcı elle göndermiştir.</summary>
        public bool IsScheduled { get; set; }

        /// <summary><c>sent</c>, <c>partial</c>, <c>failed</c> ya da <c>skipped</c>.</summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>Alıcı adresleri, virgülle.</summary>
        public string Recipients { get; set; } = string.Empty;

        /// <summary>Ulaştırılan mail adedi; günlük sınır bundan sayılır.</summary>
        public int SentCount { get; set; }

        public int? RowCount { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
