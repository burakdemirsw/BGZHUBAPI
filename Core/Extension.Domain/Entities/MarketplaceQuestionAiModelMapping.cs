using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Pazaryeri (ExtensionDefinition) başına Soru &amp; Cevap AI modeli; tüm şirketler için ortaktır ve yalnız Sistem
    /// Yöneticisi değiştirir. Eşleştirmesi olmayan pazaryerinde AI ile cevaplama ve otomatik cevaplama çalışmaz.
    /// </summary>
    public class MarketplaceQuestionAiModelMapping : BaseEntity
    {
        /// <summary>dbo.ExtensionDefinitions.Id (trendyol, hepsiburada…).</summary>
        public Guid ExtensionId { get; set; }

        /// <summary>dbo.AiProviders.Id</summary>
        public Guid AiProviderId { get; set; }

        /// <summary>dbo.AiModels.Id; boşsa sağlayıcının öncelik sırasındaki modelleri.</summary>
        public Guid? AiModelId { get; set; }

        public virtual ExtensionDefinition Extension { get; set; } = null!;
    }
}
