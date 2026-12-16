using System;
using System.Collections.Generic;
using Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI Sohbet'te hazırlanıp kaydedilen özel rapor. Sonuç değil tarif saklanır (<see cref="DefinitionJson"/>): rapor her
    /// açıldığında kaynak listeler yeniden okunur. Yalnız yazan kullanıcı görür; <see cref="IsShared"/> ise şirketi de görür.
    /// </summary>
    public class AiReport : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid CreatedUserId { get; set; }

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        /// <summary>Şirketin diğer kullanıcıları da görür ve çalıştırır; yalnız yazan kullanıcı değiştirir.</summary>
        public bool IsShared { get; set; }

        /// <summary>Raporun tarifi (<c>AiReportDefinition</c>, JSON).</summary>
        public string DefinitionJson { get; set; } = string.Empty;

        /// <summary>Kaynak liste tarihle okunuyor; rapora dönem seçilebilir.</summary>
        public bool SupportsPeriod { get; set; }

        /// <summary>Tarifte yazılı sabit tarih aralığı (ör. 01.12.2026 - 05.12.2026); yoksa null.</summary>
        public string? FixedRange { get; set; }

        /// <summary>Raporun hazırlandığı sohbet; silinmiş olabilir (FK yoktur).</summary>
        public Guid? ConversationId { get; set; }

        /// <summary>
        /// AI Sohbet'te raporu AI'sız çalıştıran kısayol, başında "/" olmadan (ör. trendyolticimaxkontrol); yoksa null.
        /// Kullanıcının kendi kısayolları arasında tekildir.
        /// </summary>
        public string? Command { get; set; }

        public DateTime? LastRunDate { get; set; }
        public int? LastRowCount { get; set; }

        public virtual Company? Company { get; set; }
        public virtual User? CreatedUser { get; set; }
        public virtual ICollection<AiReportSchedule> Schedules { get; set; } = [];
    }
}
