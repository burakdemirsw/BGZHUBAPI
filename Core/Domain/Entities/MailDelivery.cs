#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Bir kişiye gidecek / gitmiş mail (dbo.MailDeliveries): hem gönderim kuyruğu hem gönderim geçmişi. Tarihler UTC'dir.
    /// </summary>
    public class MailDelivery : BaseEntity
    {
        public Guid? CampaignId { get; set; }

        /// <summary>Kendiliğinden giden mailin şablon kodu; toplu mailde boş.</summary>
        public string? TemplateCode { get; set; }

        /// <summary>MailCategories</summary>
        public string Category { get; set; } = string.Empty;
        public Guid? CompanyId { get; set; }
        public Guid? UserId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? RecipientName { get; set; }
        public string Subject { get; set; } = string.Empty;

        /// <summary>Kendiliğinden giden mailin hazır hâli; toplu mailde boş (gönderirken kampanyadan hazırlanır).</summary>
        public string? HtmlBody { get; set; }

        /// <summary>MailDeliveryStatuses</summary>
        public string Status { get; set; } = string.Empty;
        public int AttemptCount { get; set; }
        public DateTime NextAttemptDate { get; set; }
        public DateTime? SentDate { get; set; }
        public string? ErrorMessage { get; set; }

        /// <summary>Aynı haber aynı kişiye ikinci kez yazılmasın diye benzersiz anahtar.</summary>
        public string? DedupKey { get; set; }

        public virtual MailCampaign? Campaign { get; set; }
        public virtual Company? Company { get; set; }
    }

    /// <summary>Duyuru ve tanıtım maili almak istemeyen adres (dbo.MailUnsubscribes); hesap mailleri gitmeye devam eder.</summary>
    public class MailUnsubscribe
    {
        /// <summary>Küçük harfli adres.</summary>
        public string Email { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
    }
}
