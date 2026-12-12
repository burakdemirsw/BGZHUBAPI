using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Soruya üretilen son AI taslağı (soru başına tek satır). Otomatik cevaplama işi taslağı olan soruyu yeniden
    /// işlemez; böylece aynı soru için model tekrar tekrar çağrılmaz. Kontrol isteyen taslak ekranda soruyu açınca
    /// cevap alanına gelir.
    /// </summary>
    public class MarketplaceQuestionAiDraft : BaseEntity
    {
        public Guid QuestionId { get; set; }
        public Guid CompanyId { get; set; }

        /// <summary>PENDING_REVIEW, SENT veya FAILED (<c>MarketplaceQuestionAiDraftStatuses</c>).</summary>
        public string Status { get; set; } = string.Empty;

        public string AnswerText { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public bool NeedsReview { get; set; }
        public string? ReviewReason { get; set; }
        public bool HasProductInfo { get; set; }
        public string? Model { get; set; }

        /// <summary>Cevap kullanıcı onayı olmadan, otomatik cevaplama işiyle gönderildi.</summary>
        public bool IsAutoSent { get; set; }

        /// <summary>
        /// Otomatik cevaplama bu cevabı gönderecekti ama pazaryerinde test modu açık olduğu için göndermedi; taslak
        /// kontrol bekler (Status PENDING_REVIEW).
        /// </summary>
        public bool IsTestMode { get; set; }

        public DateTime? SentDate { get; set; }
        public string? ErrorMessage { get; set; }

        public virtual MarketplaceQuestion Question { get; set; } = null!;
    }
}
