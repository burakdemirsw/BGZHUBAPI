using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Şirketin eklenti bağlantısının (ör. Ticimax sitesi) bildirim (webhook) kimliği. Sitenin webhook ekranına bütün
    /// satırlarda aynı adres anahtarı, kullanıcı adı ve şifre girilir; bildirimi hangi uygulamanın işleyeceği adresteki
    /// türden (sipariş, ürün) belirlenir. Bağlantı başına tek kayıt (dbo.CompanyExtensionWebhooks).
    /// </summary>
    public class CompanyExtensionWebhook : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid CompanyExtensionId { get; set; }

        /// <summary>Adresteki gizli anahtar (bütün şirketlerde tekil); bildirimin hangi bağlantıya ait olduğunu bulur.</summary>
        public string Token { get; set; } = string.Empty;

        /// <summary>Sitenin webhook ekranına girilen kullanıcı adı (bütün şirketlerde tekil).</summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>Şifrenin SHA-256 özeti (hex); şifre düz saklanmaz, yalnız oluşturulduğu anda bir kez gösterilir.</summary>
        public string PasswordHash { get; set; } = string.Empty;

        public Guid? LastUpdatedUserId { get; set; }

        public virtual CompanyExtension CompanyExtension { get; set; }
    }
}
