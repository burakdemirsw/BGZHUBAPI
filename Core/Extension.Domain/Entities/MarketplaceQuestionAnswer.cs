using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Pazaryeri sorusuna verilen cevap. Sağlayıcıdan gelen cevapta <see cref="AnsweredByUserId"/> boştur;
    /// sistem üzerinden verilen cevapta cevaplayan kullanıcıyı gösterir.
    /// </summary>
    public class MarketplaceQuestionAnswer : BaseEntity
    {
        public Guid QuestionId { get; set; }
        public string? ExternalAnswerId { get; set; }
        public string AnswerText { get; set; } = string.Empty;
        public DateTime? AnswerDate { get; set; }

        /// <summary>Pazaryeri cevabı reddetti (Trendyol rejectedAnswer).</summary>
        public bool IsRejected { get; set; }

        public string? RejectReason { get; set; }
        public Guid? AnsweredByUserId { get; set; }

        public virtual MarketplaceQuestion Question { get; set; } = null!;
        public virtual User? AnsweredByUser { get; set; }
    }
}
