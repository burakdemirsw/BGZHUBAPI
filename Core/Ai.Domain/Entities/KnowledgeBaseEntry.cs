using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Ortak bilgi bankası kaydı (dbo.KnowledgeBaseEntries): AI uygulamalarının bilgi ve talimatları tek tabloda, uygulama
    /// (<see cref="AppCode"/>) ve şirket (<see cref="CompanyId"/>) kolonlarıyla ayrılır. CompanyId boş kayıt geneldir,
    /// bütün şirketlerde geçer ve yalnız Sistem Yöneticisi değiştirir; talimat kullanımlı tipteki kayıtlar da yalnız
    /// Sistem Yöneticisi'nindir. ExtensionId doluysa kayıt yalnız o eklentiyle (ör. @trendyol) yapılan işte kullanılır.
    /// </summary>
    public class KnowledgeBaseEntry : BaseEntity
    {
        /// <summary>Kaydın uygulaması (Applications.Code, ör. AI_CHAT).</summary>
        public string AppCode { get; set; } = string.Empty;

        /// <summary>Kaydın şirketi; null ise genel kayıt (bütün şirketler).</summary>
        public Guid? CompanyId { get; set; }

        public Guid TypeId { get; set; }

        /// <summary>dbo.ExtensionDefinitions.Id; null ise uygulamanın bütün eklentileri.</summary>
        public Guid? ExtensionId { get; set; }

        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;

        /// <summary>Talimatın eklenme koşulu (uygulamaya özel kod, ör. no_tool); null ise her zaman.</summary>
        public string? Condition { get; set; }

        /// <summary>Konu (Soru &amp; Cevap: shipping, return, size…); uygulama kullanmıyorsa null.</summary>
        public string? Category { get; set; }

        /// <summary>Doluysa kayıt yalnız bu ürünün sorusunda kullanılır (pazaryeri ürün kodu).</summary>
        public string? ProductCode { get; set; }

        /// <summary>Kaydı AI önerdi (geçmiş cevaplardan); pasif gelir, kullanıcı aktif edince kullanılır.</summary>
        public bool IsAiSuggested { get; set; }

        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Hafıza kaydı (AI'ın kullanıcının kararından yazdığı not): <c>company</c> firmadaki herkese, <c>personal</c> yalnız
        /// <see cref="OwnerUserId"/>'ye geçer. Null ise Bilgi Bankası'nın kendi kaydıdır; hafıza kayıtları Bilgi Bankası
        /// ekranında ve onun AI metninde yer almaz (AiMemoryScopes).
        /// </summary>
        public string? MemoryScope { get; set; }

        /// <summary>Kişisel hafızanın sahibi; firma hafızasında ve Bilgi Bankası kaydında null.</summary>
        public Guid? OwnerUserId { get; set; }

        /// <summary>Hafıza kaydını yazdıran kullanıcı.</summary>
        public Guid? CreatedByUserId { get; set; }

        /// <summary>Hafıza kaydının nedeni (kullanıcının sözüyle).</summary>
        public string? Reason { get; set; }

        /// <summary>Hafıza kaydının çıktığı AI Sohbet sohbeti.</summary>
        public Guid? ConversationId { get; set; }

        public virtual Company? Company { get; set; }
        public virtual KnowledgeBaseType KnowledgeType { get; set; } = null!;
    }
}
