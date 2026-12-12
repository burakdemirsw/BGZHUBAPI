using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Soru &amp; Cevap Merkezi'nde şirketin ortak hazır cevabı. Cevap alanında "/" + <see cref="ShortCode"/> yazılarak ya
    /// da listeden seçilerek cevaba eklenir; pazaryerine kendiliğinden gönderilmez. Pasif kayıt listede görünmez.
    /// </summary>
    public class MarketplaceQuestionCannedAnswer : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public string Title { get; set; } = string.Empty;

        /// <summary>"/" ile aranan kısayol (küçük harf, rakam, tire); şirket içinde tekildir.</summary>
        public string ShortCode { get; set; } = string.Empty;

        public string Content { get; set; } = string.Empty;
        public bool IsActive { get; set; }

        public virtual Company Company { get; set; } = null!;
    }
}
