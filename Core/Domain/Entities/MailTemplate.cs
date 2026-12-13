#nullable enable

using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Müşteri maili şablonu (dbo.MailTemplates). Kodlu satır, hazır şablonun (MailTemplateCatalog) panelde değiştirilmiş
    /// hâlidir; satır yoksa hazır metin kullanılır. Kodsuz satır Sistem Yöneticisi'nin kendi şablonudur.
    /// </summary>
    public class MailTemplate : BaseEntity, IMailContent
    {
        public string? Code { get; set; }
        public string Name { get; set; } = string.Empty;

        /// <summary>MailCategories</summary>
        public string Category { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Heading { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string? ButtonText { get; set; }
        public string? ButtonUrl { get; set; }

        /// <summary>Kendiliğinden giden mail (kodlu şablon) kapalıysa gönderilmez.</summary>
        public bool IsActive { get; set; } = true;
    }

    /// <summary>Mailin yazılan kısmı; görünümü MailRenderer verir. Metin düz yazıdır, HTML kabul etmez.</summary>
    public interface IMailContent
    {
        string Subject { get; }
        string Heading { get; }
        string Body { get; }
        string? ImageUrl { get; }
        string? ButtonText { get; }
        string? ButtonUrl { get; }
    }
}
