using System;
using System.Threading.Tasks;
using Application.DTOs.Auth;

namespace Application.Services
{
    /// <summary>
    /// Bir hesap aynı anda tek cihazda açık olur: son giriş geçerlidir, önceki cihazın oturumu kapanır. Aynı tarayıcının
    /// sekmeleri token'ı paylaştığı için tek oturum sayılır. Yalnız <c>Token:SingleSession</c> <c>true</c> ise uygulanır.
    /// </summary>
    public interface IUserSessionService
    {
        /// <summary>Yeni oturumu geçerli yapar ve kullanıcının açık sayfalarına haber verir.</summary>
        Task StartAsync(Guid userId, Guid sessionId);

        /// <summary>
        /// Şifre değişti: hesap bütün cihazlarda kapanır, açık sayfalara haber verilir. Kullanıcı yeniden giriş yapana kadar
        /// hiçbir token geçerli değildir.
        /// </summary>
        Task CloseAllAsync(Guid userId);

        /// <summary>Kullanıcının geçerli oturumu; hiç yoksa null.</summary>
        Task<Guid?> GetActiveIdAsync(Guid userId);

        /// <summary>
        /// Token'daki oturum hâlâ geçerli mi? Oturum taşımayan eski token, kullanıcı yeniden giriş yapana kadar geçerlidir.
        /// </summary>
        Task<UserSessionState> GetStateAsync(Guid userId, Guid? sessionId);
    }
}
