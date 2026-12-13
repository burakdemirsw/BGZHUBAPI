using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Şirketin OpenAI projesi ve o projedeki API anahtarı (şirket başına tek satır). Harcama OpenAI'da şirket bazında
    /// ayrılsın diye şirketin AI istekleri bu anahtarla gider; satır, anahtar ya da açık olma durumu yoksa ortak anahtar
    /// (AiProviderSettings) kullanılır. Anahtar silinince satır ve proje kalır: OpenAI'da proje silinemez, yeniden
    /// anahtar açılınca aynı proje kullanılır ve harcama geçmişi bölünmez.
    /// </summary>
    public class CompanyAiKey : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>OpenAI projesinin kimliği (proj_…).</summary>
        public string OpenAiProjectId { get; set; } = string.Empty;

        /// <summary>Projenin OpenAI'daki adı (açıldığı andaki şirket adı).</summary>
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>Anahtarın sahibi servis hesabı; hesap silinince anahtar da geçersiz olur. Anahtar yoksa boş.</summary>
        public string? ServiceAccountId { get; set; }

        /// <summary>Şifreli anahtar (SecretCipher); açık hâli hiçbir uçtan dönmez. Anahtar yoksa boş.</summary>
        public string? EncryptedApiKey { get; set; }

        /// <summary>Anahtarın son dört karakteri: OpenAI panelindeki anahtarla eşleştirmek için.</summary>
        public string? ApiKeyHint { get; set; }

        public DateTime? KeyCreatedDate { get; set; }

        /// <summary>Kapalıysa anahtar durur ama istekler ortak anahtarla gider.</summary>
        public bool IsEnabled { get; set; }

        /// <summary>OpenAI'ın anahtarı geçersiz sayıp isteğin ortak anahtarla gönderildiği son an; anahtar yenilenince boşalır.</summary>
        public DateTime? LastRejectedDate { get; set; }

        public virtual Company Company { get; set; } = null!;
    }
}
