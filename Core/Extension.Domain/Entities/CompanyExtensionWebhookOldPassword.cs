using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Yenisiyle değiştirilen bildirim (webhook) şifresi. Sitedeki satırlar yeni şifreyle güncellenene kadar bildirimler
    /// kesilmesin diye değiştirilen her şifre <see cref="ExtensionWebhookCodes.OldPasswordHours"/> saat daha kabul edilir
    /// (dbo.CompanyExtensionWebhookOldPasswords).
    /// </summary>
    public class CompanyExtensionWebhookOldPassword : BaseEntity
    {
        public Guid CompanyExtensionWebhookId { get; set; }

        /// <summary>Şifrenin SHA-256 özeti (hex).</summary>
        public string PasswordHash { get; set; } = string.Empty;

        /// <summary>Bu andan sonra kabul edilmez (UTC).</summary>
        public DateTime ExpiresAt { get; set; }

        /// <summary>Site bu eski şifreyle en son ne zaman bildirim gönderdi (UTC); hiç göndermediyse null.</summary>
        public DateTime? LastUsedDate { get; set; }
    }
}
