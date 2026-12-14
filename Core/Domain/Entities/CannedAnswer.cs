#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Şirketin ortak hazır cevabı (dbo.CannedAnswers). Bütün uygulamaların hazır cevapları bu tablodadır, uygulama
    /// <see cref="AppCode"/> ile ayrılır. Cevap alanında "/" + <see cref="ShortCode"/> yazılarak ya da listeden seçilerek
    /// cevaba eklenir; müşteriye kendiliğinden gönderilmez.
    /// </summary>
    public class CannedAnswer : BaseEntity
    {
        /// <summary>Hazır cevabın ait olduğu uygulama (CannedAnswerApps).</summary>
        public string AppCode { get; set; } = string.Empty;

        public Guid CompanyId { get; set; }

        /// <summary>Listede görünen ad.</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>"/" ile aranan kısayol (küçük harf, rakam, tire); şirketin aynı uygulamasında tekildir.</summary>
        public string ShortCode { get; set; } = string.Empty;

        public string Content { get; set; } = string.Empty;

        /// <summary>Pasif kayıt cevap alanında önerilmez.</summary>
        public bool IsActive { get; set; } = true;

        public virtual Company Company { get; set; } = null!;
    }
}
