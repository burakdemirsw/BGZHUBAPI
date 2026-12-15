using System;

namespace Domain.Entities
{
    /// <summary>
    /// Kullanıcının geçerli oturumu (dbo.UserSessions). Kullanıcı başına tek satırdır: yeni giriş satırı değiştirir ve
    /// önceki cihazın token'ı geçersiz olur. Satır yoksa kullanıcı bu kural geldiğinden beri giriş yapmamıştır.
    /// </summary>
    public class UserSession
    {
        public Guid UserId { get; set; }

        /// <summary>
        /// Son girişte üretilen kimlik; token'da da taşınır (<c>TokenClaimNames.SessionId</c>). Şifre değişince
        /// <see cref="Guid.Empty"/> olur: yeniden giriş yapılana kadar hiçbir token geçerli değildir.
        /// </summary>
        public Guid SessionId { get; set; }

        /// <summary>Girişin yapıldığı ya da oturumların kapatıldığı an (UTC).</summary>
        public DateTime StartedDate { get; set; }
    }
}
