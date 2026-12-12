#nullable enable

using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Sunucunun bildirim anahtarı (VAPID); bütün şirketlerde ortaktır, tek kayıttır ve ilk kullanımda kendiliğinden
    /// oluşur. Değişirse bildirimleri açmış bütün cihazların yeniden açması gerekir: silinmez.
    /// </summary>
    public class PushServerKey : BaseEntity
    {
        /// <summary>Açık anahtar (base64url, 65 bayt); tarayıcıya verilir.</summary>
        public string PublicKey { get; set; } = string.Empty;

        /// <summary>Gizli anahtar (base64url, 32 bayt); API dışına çıkmaz.</summary>
        public string PrivateKey { get; set; } = string.Empty;
    }
}
