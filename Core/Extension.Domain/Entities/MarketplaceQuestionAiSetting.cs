using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Şirketin Soru &amp; Cevap AI varsayılanları (şirket başına tek satır): varsayılan ton ve cevap uzunluğu. Model
    /// pazaryerine göre ortaktır (<see cref="MarketplaceQuestionAiModelMapping"/>); otomatik cevaplama
    /// <see cref="MarketplaceQuestionAiChannelSetting"/>'tedir. Mağaza bilgileri ve talimat bilgi kaynaklarındadır.
    /// </summary>
    public class MarketplaceQuestionAiSetting : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>friendly veya formal.</summary>
        public string DefaultTone { get; set; } = "friendly";

        /// <summary>Varsayılan cevap uzunluğu: short, medium veya long.</summary>
        public string DefaultLength { get; set; } = "medium";

        /// <summary>
        /// AI'ın yazdığı her cevabın sonuna olduğu gibi eklenen metin (imza, teşekkür); boşsa eklenmez. Elle yazılan
        /// cevaba yalnız <see cref="AddFooterToManualAnswers"/> açıksa eklenir.
        /// </summary>
        public string? AnswerFooter { get; set; }

        /// <summary>
        /// Açıksa <see cref="AnswerFooter"/> panelden gönderilen her cevabın sonuna da eklenir (gönderilirken; metin
        /// zaten onunla bitiyorsa ikinci kez eklenmez).
        /// </summary>
        public bool AddFooterToManualAnswers { get; set; }

        /// <summary>
        /// Ürün bilgisinin de okunduğu e-ticaret sitesi (şirketin Ticimax / ikas / Shopify eklentisi); boşsa site kullanılmaz.
        /// Eklentiye FK yoktur: eklenti silinir ya da kapatılırsa site okunmaz, ayar ekranı seçimi boş gösterir.
        /// </summary>
        public Guid? SiteCompanyExtensionId { get; set; }

        /// <summary>
        /// Siteye ne zaman bakılacağı (MarketplaceQuestionSiteLookupModes): missing = ürün pazaryerinden okunamazsa,
        /// always = her soruda (pazaryerinde yazmayan bilgi için).
        /// </summary>
        public string SiteLookupMode { get; set; } = "missing";

        /// <summary>
        /// AI cevabı hazırlarken soruda şikâyet görürse şikâyeti Müşteri Şikâyetleri'ne kaydeder (varsayılan açık; satır yoksa da
        /// açık sayılır). Test Alanı'ndaki sorular kaydedilmez.
        /// </summary>
        public bool IsComplaintRecordEnabled { get; set; } = true;

        public virtual Company Company { get; set; } = null!;
    }
}
