using System;
using Domain.Entities;
using Domain.Entities.Common;
using Extension.Domain.Entities;

namespace OrderTracking.Domain.Entities
{
    /// <summary>
    /// Şirketin müşteriye gönderdiği sipariş bağlantısı: bağlantıyı açan müşteri SMS doğrulaması
    /// yapmadan siparişin detayını görür ve iade talebi açabilir. Siparişi bağlantıdaki
    /// <see cref="Token"/> temsil eder; şirket, sağlayıcı ve sipariş numarası istekten değil
    /// kayıttan okunur, böylece müşteri başka bir siparişe geçemez.
    /// </summary>
    /// <remarks>
    /// Bağlantıyı personel açar (<see cref="CreatedUserId"/>). Süre şirket ayarıdır
    /// (<c>order_tracking_link_lifetime_days</c>); süresi dolan ya da <see cref="IsActive"/> false
    /// yapılan bağlantı açılmaz. Aynı siparişe birden çok bağlantı açılabilir.
    /// </remarks>
    public class OrderTrackingLink : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>dbo.ExtensionDefinitions (Id) — siparişin okunacağı sağlayıcı (ticimax ...).</summary>
        public Guid ExtensionId { get; set; }

        /// <summary>Sağlayıcıdaki sipariş numarası (sağlayıcının döndüğü biçimde).</summary>
        public string OrderNumber { get; set; } = string.Empty;

        /// <summary>Bağlantının tahmin edilemeyen anahtarı (32 bayt rastgele, base64url).</summary>
        public string Token { get; set; } = string.Empty;

        /// <summary>Bağlantının geçerlilik bitişi (UTC).</summary>
        public DateTime ExpireDate { get; set; }

        /// <summary>Personel bağlantıyı kapatırsa false; süre dolmasa da açılmaz.</summary>
        public bool IsActive { get; set; }

        /// <summary>Bağlantıyı oluşturan personel (dbo.Users). Servis çağrısında boş kalabilir.</summary>
        public Guid? CreatedUserId { get; set; }

        /// <summary>Müşterinin bağlantıyı kaç kez açtığı.</summary>
        public int AccessCount { get; set; }

        /// <summary>Müşterinin bağlantıyı son açtığı an (UTC).</summary>
        public DateTime? LastAccessDate { get; set; }

        /// <summary>Bağlantının müşteriye en son SMS ile gönderildiği an (UTC).</summary>
        public DateTime? SmsSentDate { get; set; }

        // Navigation properties
        public virtual Company Company { get; set; } = null!;
        public virtual ExtensionDefinition Extension { get; set; } = null!;
    }
}
