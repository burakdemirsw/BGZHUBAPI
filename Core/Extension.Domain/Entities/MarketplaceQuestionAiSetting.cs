using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Şirketin Soru &amp; Cevap AI varsayılanları (şirket başına tek satır): varsayılan ton ve cevap uzunluğu. Model
    /// pazaryerine göre ortaktır (<see cref="MarketplaceQuestionAiModelMapping"/>); otomatik cevaplama
    /// <see cref="MarketplaceQuestionAiChannelSetting"/>'tedir. Mağaza bilgileri ve talimat bilgi kaynaklarındadır.
    /// </summary>
    public class MarketplaceQuestionAiSetting : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>friendly veya formal.</summary>
        public string DefaultTone { get; set; } = "friendly";

        /// <summary>Varsayılan cevap uzunluğu: short, medium veya long.</summary>
        public string DefaultLength { get; set; } = "medium";

        public virtual Company Company { get; set; } = null!;
    }
}
