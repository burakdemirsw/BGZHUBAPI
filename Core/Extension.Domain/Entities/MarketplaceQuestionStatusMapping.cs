using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Sağlayıcının ham soru durumunu (Trendyol "WAITING_FOR_ANSWER", Hepsiburada "1") normalize duruma çevirir.
    /// Yeni sağlayıcı veya yeni ham durum için kod değişmez, satır eklenir.
    /// </summary>
    public class MarketplaceQuestionStatusMapping : BaseEntity
    {
        public Guid ExtensionId { get; set; }
        public string SourceStatus { get; set; } = string.Empty;

        /// <summary>dbo.MarketplaceQuestionStatuses (Code).</summary>
        public string StatusCode { get; set; } = string.Empty;

        public virtual ExtensionDefinition Extension { get; set; } = null!;
        public virtual MarketplaceQuestionStatus Status { get; set; } = null!;
    }
}
