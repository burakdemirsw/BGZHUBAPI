using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Şirketin bir pazaryeri (CompanyExtension) için otomatik cevaplama ayarı. Satır yoksa otomatik cevaplama kapalıdır.
    /// Model şirkete göre değil pazaryerine göre seçilir (<see cref="MarketplaceQuestionAiModelMapping"/>).
    /// </summary>
    public class MarketplaceQuestionAiChannelSetting : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid CompanyExtensionId { get; set; }

        /// <summary>Açıksa zamanlanmış iş bu pazaryerinin açık sorularını AI ile cevaplar.</summary>
        public bool IsAutoAnswerEnabled { get; set; }

        /// <summary>Otomatik gönderilebilecek konular, virgülle (size_recommendation,stock…).</summary>
        public string AutoAnswerCategories { get; set; } = string.Empty;

        /// <summary>
        /// AI kontrol istese de cevabı gönderilecek konular, virgülle (<see cref="AutoAnswerCategories"/> içinden). Listede
        /// olmayan konuda AI'ın emin olmadığı cevap taslakta onay bekler.
        /// </summary>
        public string AlwaysSendCategories { get; set; } = string.Empty;

        /// <summary>
        /// Test modu: otomatik cevaplama soruları AI ile cevaplar ama pazaryerine göndermez; gönderilecek cevap taslak
        /// olarak kontrol bekler. Kullanıcının elle gönderdiği cevabı etkilemez.
        /// </summary>
        public bool IsTestMode { get; set; }

        public virtual CompanyExtension CompanyExtension { get; set; } = null!;
    }
}
