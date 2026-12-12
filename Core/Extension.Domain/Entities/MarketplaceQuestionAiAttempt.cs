using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Soru için yapılan her AI denemesi ve sonucu (AI Geçmişi). <see cref="MarketplaceQuestionAiDraft"/> sorunun yalnız son
    /// taslağını tutar ve yeni taslakta üzerine yazılır; bu tablo hiçbir denemeyi silmez. AI'a giden tam metin ve ham
    /// cevap AiRequestLogs'tadır (SourceRecordId = soru); deneme <see cref="StartedDate"/> - <see cref="BaseEntity.CreatedDate"/>
    /// aralığındaki loglarla eşlenir.
    /// </summary>
    public class MarketplaceQuestionAiAttempt : BaseEntity
    {
        public Guid QuestionId { get; set; }
        public Guid CompanyId { get; set; }

        /// <summary>Denemeyi başlatan kullanıcı; otomatik cevaplamada boş.</summary>
        public Guid? UserId { get; set; }

        /// <summary>AiRequestSources kodu: mq-draft (AI ile Cevapla) ya da mq-auto-answer (otomatik cevaplama).</summary>
        public string RequestSource { get; set; } = string.Empty;

        /// <summary>AI çağrısının başladığı an (UTC); log eşlemesinin alt sınırı.</summary>
        public DateTime StartedDate { get; set; }

        public string? Model { get; set; }
        public string? Tone { get; set; }
        public string? Length { get; set; }

        // AI'ın gördükleri
        public bool HasProductInfo { get; set; }
        public int KnowledgeCount { get; set; }
        public int CustomerHistoryCount { get; set; }
        public int ApprovedAnswerCount { get; set; }

        // AI'ın cevabı
        public string? AnswerText { get; set; }
        public string? Category { get; set; }
        public bool NeedsReview { get; set; }
        public string? ReviewReason { get; set; }

        /// <summary>Modelin kendi yazdığı kısa gerekçe (hangi bilgiye dayandı); modelin beyanıdır, iç hesabı değildir.</summary>
        public string? Reasoning { get; set; }

        /// <summary>
        /// Sonuç (<c>MarketplaceQuestionAiAttemptOutcomes</c>): draft (kullanıcıya taslak gösterildi), sent (kullanıcı
        /// gönderdi), auto_sent, held (otomatik cevaplama bekletti), failed.
        /// </summary>
        public string Outcome { get; set; } = string.Empty;

        /// <summary>held / failed nedeni kodu (<c>MarketplaceQuestionAiHoldReasons</c>); raporda gruplanır.</summary>
        public string? OutcomeReason { get; set; }

        /// <summary>Sonucun ekranda okunacak açıklaması.</summary>
        public string? OutcomeNote { get; set; }

        public DateTime? OutcomeDate { get; set; }

        /// <summary>sent: kullanıcı taslağı değiştirmeden gönderdi.</summary>
        public bool IsSentUnchanged { get; set; }

        public string? ErrorMessage { get; set; }
        public long? DurationMs { get; set; }
        public int? TotalTokens { get; set; }
        public decimal? CostUsd { get; set; }

        public virtual MarketplaceQuestion Question { get; set; } = null!;
    }
}
