using System;

namespace Domain.Entities
{
    /// <summary>
    /// Paket ve AI kredisi ödemelerinin geçtiği PayTR mağazası (dbo.PayTrSettings, tek satır; Paketler > Kartla Ödeme).
    /// Parola ve gizli anahtar panele geri gönderilmez, loga yazılmaz.
    /// </summary>
    public class PayTrSetting
    {
        public const int SingleId = 1;

        public int Id { get; set; } = SingleId;

        public string MerchantId { get; set; } = string.Empty;
        public string MerchantKey { get; set; } = string.Empty;
        public string MerchantSalt { get; set; } = string.Empty;

        /// <summary>Deneme ödemesi: para çekilmez; paketi bedava vermemek için yalnız Sistem Yöneticisi ödeyebilir.</summary>
        public bool IsTestMode { get; set; } = true;

        /// <summary>Kartla ödeme açık mı; yalnız bilgileri PayTR kabul edince açılır.</summary>
        public bool IsActive { get; set; }

        public Guid? UpdatedUserId { get; set; }
        public DateTime UpdatedDate { get; set; }

        /// <summary>Bu kullanıcı kartla ödeyebilir mi.</summary>
        public bool IsOpenFor(bool isSystemAdmin) => IsActive && (!IsTestMode || isSystemAdmin);
    }
}
