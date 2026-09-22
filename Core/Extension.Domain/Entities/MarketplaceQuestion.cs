using System;
using System.Collections.Generic;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Pazaryerinden (Trendyol, Hepsiburada ...) çekilen müşteri sorusu. Şirket ve sağlayıcı, bağlı olduğu
    /// <see cref="CompanyExtension"/> üzerinden Id ile bilinir; sağlayıcı adı metin olarak tutulmaz.
    /// Tekillik: (CompanyExtensionId, ExternalQuestionId).
    /// </summary>
    public class MarketplaceQuestion : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid CompanyExtensionId { get; set; }

        /// <summary>Sağlayıcıdaki soru kimliği (Trendyol id, Hepsiburada soru numarası).</summary>
        public string ExternalQuestionId { get; set; } = string.Empty;

        public string QuestionText { get; set; } = string.Empty;
        public string? Subject { get; set; }

        /// <summary>dbo.MarketplaceQuestionStatuses (Code); ham durum eşlenemediyse null.</summary>
        public string? StatusCode { get; set; }

        /// <summary>Sağlayıcının ham durumu; eşleme tablosunda karşılığı aranır.</summary>
        public string? SourceStatus { get; set; }

        // Müşteri ve ürün sağlayıcıya aittir; bu veritabanında karşılık gelen kayıt olmadığı için kaynak değeri tutulur.
        public string? CustomerName { get; set; }
        public string? ExternalCustomerId { get; set; }
        public string? ProductName { get; set; }
        public string? ProductCode { get; set; }
        public string? Barcode { get; set; }
        public string? ProductUrl { get; set; }
        public string? ImageUrl { get; set; }
        public string? OrderNumber { get; set; }

        public bool? IsPublic { get; set; }
        public DateTime QuestionDate { get; set; }

        /// <summary>Cevaplama için son tarih (Hepsiburada expireDate).</summary>
        public DateTime? ExpireDate { get; set; }

        public DateTime? SourceLastModifiedDate { get; set; }

        /// <summary>Sağlayıcı verisinin SHA-256 özeti; değişmeyen soru tekrar yazılmaz. Ham JSON saklanmaz.</summary>
        public string PayloadHash { get; set; } = string.Empty;

        public DateTime LastSyncedDate { get; set; }

        public virtual Company Company { get; set; } = null!;
        public virtual CompanyExtension CompanyExtension { get; set; } = null!;
        public virtual MarketplaceQuestionStatus? Status { get; set; }
        public virtual ICollection<MarketplaceQuestionAnswer> Answers { get; set; } = [];
    }
}
