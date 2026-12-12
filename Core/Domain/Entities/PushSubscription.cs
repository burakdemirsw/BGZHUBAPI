#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Telefon / tarayıcı bildirimlerini açmış cihaz (Web Push). Kullanıcıya bağlıdır: kullanıcı silinince, şifresi
    /// sıfırlanınca ya da cihazda bildirimleri kapatınca kayıt silinir; pasif kullanıcıya bildirim gitmez.
    /// </summary>
    public class PushSubscription : BaseEntity
    {
        public Guid UserId { get; set; }

        /// <summary>Bildirim servisinin (Google, Apple, Mozilla, Microsoft) bu cihaz için verdiği adres.</summary>
        public string Endpoint { get; set; } = string.Empty;

        /// <summary>Adresin SHA-256 özeti (hex); bir cihaz tek kayıttır.</summary>
        public string EndpointHash { get; set; } = string.Empty;

        /// <summary>Cihazın açık anahtarı (base64url); bildirim bununla şifrelenir.</summary>
        public string P256dh { get; set; } = string.Empty;

        /// <summary>Cihazın paylaştığı doğrulama değeri (base64url).</summary>
        public string Auth { get; set; } = string.Empty;

        public virtual User User { get; set; } = null!;
    }
}
