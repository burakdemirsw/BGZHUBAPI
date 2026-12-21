using System;

namespace Domain.Entities
{
    /// <summary>
    /// Şirketin otomatik yenileme için kayıtlı kartı (dbo.SubscriptionCards; şirkette en çok bir aktif kart). Kartın kendisi PayTR'de
    /// saklanır, bizde yalnız PayTR'nin verdiği anahtarlar (utoken: şirket, ctoken: kart) şifreli ve ekranda gösterilecek bilgiler
    /// (son dört hane, banka, son kullanma) durur. Anahtarlar panele dönmez, loga yazılmaz.
    /// </summary>
    public class SubscriptionCard
    {
        public Guid Id { get; set; }
        public Guid CompanyId { get; set; }

        /// <summary>Kartı kaydeden kullanıcı; otomatik yenileme ödemesi onun adına açılır.</summary>
        public Guid? UserId { get; set; }

        /// <summary>PayTR kullanıcı anahtarı (utoken), şifreli.</summary>
        public string UToken { get; set; } = string.Empty;

        /// <summary>PayTR kart anahtarı (ctoken), şifreli.</summary>
        public string CToken { get; set; } = string.Empty;

        public string Last4 { get; set; } = string.Empty;

        /// <summary>VISA, MASTERCARD, TROY…</summary>
        public string? CardSchema { get; set; }
        public string? BankName { get; set; }
        public int ExpiryMonth { get; set; }
        public int ExpiryYear { get; set; }

        /// <summary>Kart kaydedilirken ödeme yapanın IP'si; otomatik yenileme ödemesinde PayTR'ye bu gider.</summary>
        public string? UserIp { get; set; }

        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; }
        public DateTime UpdatedDate { get; set; }
    }
}
