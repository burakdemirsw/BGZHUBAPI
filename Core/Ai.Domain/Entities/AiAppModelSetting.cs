using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI uygulamasının (AI Sohbet, Soru &amp; Cevap, Web Sitesi AI Asistanı) modeli: uygulama + şirket başına tek satır.
    /// CompanyId boşsa uygulamanın bütün şirketler için varsayılanıdır. AiModelId boşsa sağlayıcının modelleri öncelik
    /// sırasıyla denenir. Sağlayıcı / model için FK yoktur: pasife alınan ya da silinen seçimi servis atlar.
    /// </summary>
    public class AiAppModelSetting : BaseEntity
    {
        /// <summary>Uygulama kodu (dbo.Applications.Code; KnowledgeBaseApps).</summary>
        public string AppCode { get; set; } = string.Empty;

        /// <summary>Boşsa genel varsayılan (bütün şirketler).</summary>
        public Guid? CompanyId { get; set; }

        public Guid AiProviderId { get; set; }

        /// <summary>Boşsa sağlayıcının öncelik sırası.</summary>
        public Guid? AiModelId { get; set; }

        public virtual Company? Company { get; set; }
    }
}
