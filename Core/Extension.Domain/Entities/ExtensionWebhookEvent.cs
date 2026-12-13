using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Eklentiden gelen bildirimin kaydı (dbo.ExtensionWebhookEvents): ne geldi, hangi uygulama aldı. Bildirimi işleyen
    /// uygulama kendi işleme kaydını ayrıca tutar (ör. E-Ticaret SMS → OrderSmsWebhookEvents). 30 günden eskiler silinir.
    /// </summary>
    public class ExtensionWebhookEvent : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid CompanyExtensionId { get; set; }

        /// <summary>Sağlayıcı (<see cref="ExtensionWebhookCodes.Providers"/>).</summary>
        public string ProviderCode { get; set; } = string.Empty;

        /// <summary>Bildirimin türü, adresten (<see cref="ExtensionWebhookCodes.Resources"/>: order, order-created, product).</summary>
        public string Resource { get; set; } = string.Empty;

        /// <summary>Bildirimdeki kaydın numarası (sipariş no, ürün kimliği); bulunamazsa null.</summary>
        public string? ExternalId { get; set; }

        /// <summary>Gelen veri; şifre ve kişisel bilgiler (e-posta, telefon, adres) çıkarılmış hâli.</summary>
        public string? Payload { get; set; }

        /// <summary><see cref="ExtensionWebhookCodes.EventStatuses"/>.</summary>
        public byte StatusCode { get; set; }

        /// <summary>Bildirimi alan uygulamaların sonucu ya da neden işlenmediği.</summary>
        public string? ResultMessage { get; set; }
    }
}
