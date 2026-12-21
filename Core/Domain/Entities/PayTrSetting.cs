using System;
using System.Collections.Generic;
using System.Linq;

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

        /// <summary>
        /// Deneme ortamı: PayTR'ye gidilmez, ödemenin sonucu ekranda seçilir (başarılı / reddedildi); lisans ve kredi gerçek
        /// ödemedeki gibi tanımlanır. Para alınmadığı için yalnız <see cref="SimulationEmails"/>'teki kullanıcılar kullanır;
        /// Sistem Yöneticisi de listede değilse gerçek PayTR'ye gider (şirketi gerçek müşteri olabilir).
        /// </summary>
        public bool IsSimulationMode { get; set; }

        /// <summary>Deneme ortamını kullanacak kullanıcıların e-postaları, küçük harfle ve virgülle ayrılmış.</summary>
        public string? SimulationEmails { get; set; }

        /// <summary>
        /// Kart saklama ve otomatik yenileme açık mı. PayTR mağazaya Direkt API, kart saklama ve tekrarlayan ödeme (Non3D) yetkisi
        /// verdikten sonra Sistem Yöneticisi açar; kapalıyken kart kaydedilmez, otomatik yenileme ödemesi çekilmez.
        /// </summary>
        public bool IsAutoRenewEnabled { get; set; }

        /// <summary>Bu kullanıcı kartla ödeyebilir mi (gerçek PayTR).</summary>
        public bool IsOpenFor(bool isSystemAdmin) => IsActive && (!IsTestMode || isSystemAdmin);

        /// <summary>Bu kullanıcı kartını kaydedip otomatik yenileme açabilir mi.</summary>
        public bool IsAutoRenewOpenFor(bool isSystemAdmin) => IsAutoRenewEnabled && IsOpenFor(isSystemAdmin);

        /// <summary>Bu kullanıcının ödemesi deneme ortamında mı alınır.</summary>
        public bool IsSimulationFor(string? email) =>
            IsSimulationMode && !string.IsNullOrWhiteSpace(email) && SimulationEmailList.Contains(email.Trim(), StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<string> SimulationEmailList =>
            (SimulationEmails ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }
}
