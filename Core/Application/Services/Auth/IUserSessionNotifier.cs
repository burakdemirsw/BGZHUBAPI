using System;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>Oturumun değiştiğini kullanıcının açık sayfalarına haber verir; oturumu kapanan sayfa giriş ekranına döner.</summary>
    public interface IUserSessionNotifier
    {
        /// <summary>Hesaba yeni giriş yapıldı.</summary>
        Task NotifyStartedAsync(Guid userId, Guid sessionId);

        /// <summary>Şifre değişti, hesap bütün cihazlarda kapandı.</summary>
        Task NotifyAllClosedAsync(Guid userId);
    }
}
