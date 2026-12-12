using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Soru &amp; Cevap AI'ının şirkete özel bilgi kaynağı. Tipi (<see cref="KnowledgeType"/>, ortak liste) AI'da nasıl
    /// kullanılacağını belirler: bilgi kullanımlı tipte mağazanın kargo, iade, beden kuralı gibi bir bilgisi (aktifse cevap
    /// taslağına girer; <see cref="ProductCode"/> doluysa yalnız o ürünün sorularında), talimat kullanımlı tipte AI
    /// talimatının bir bölümü (yalnız Sistem Yöneticisi değiştirir). AI'ın geçmiş cevaplardan çıkardığı öneriler pasif gelir.
    /// </summary>
    public class MarketplaceQuestionKnowledgeSource : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;

        /// <summary>dbo.MarketplaceQuestionKnowledgeTypes.Id</summary>
        public Guid TypeId { get; set; }

        /// <summary>Talimat bölümlerinin sırası (küçük önce); bilgi kayıtlarında kullanılmaz.</summary>
        public int SortOrder { get; set; }

        /// <summary>shipping, return, size, product, campaign, general (<c>MarketplaceQuestionKnowledgeCategories</c>); talimatta general.</summary>
        public string Category { get; set; } = string.Empty;

        /// <summary>Pazaryeri ürün kodu (Trendyol productMainId); boşsa mağazanın tüm sorularında geçerlidir.</summary>
        public string? ProductCode { get; set; }

        public bool IsActive { get; set; }

        /// <summary>Kaynak AI tarafından geçmiş soru-cevaplardan önerildi.</summary>
        public bool IsAiSuggested { get; set; }

        public virtual Company Company { get; set; } = null!;
        public virtual MarketplaceQuestionKnowledgeType KnowledgeType { get; set; } = null!;
    }
}
