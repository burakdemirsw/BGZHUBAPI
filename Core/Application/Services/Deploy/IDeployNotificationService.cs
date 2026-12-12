#nullable enable

using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Yayın bildirimleri (yapılan / başarısız yayın, reddedilen yayın isteği) için mail gönderir.
    /// </summary>
    public interface IDeployNotificationService
    {
        /// <summary>
        /// Bildirimi varsayılan mail hesabından (MailSettings, IsFirst) dbo.DeployNotifyEmails'teki aktif alıcılara düz
        /// metin olarak gönderir; alıcı yoksa hesabın kendi adresine gider. Hata fırlatmaz:
        /// gönderilemezse AppLogs'a yazar, yayının sonucu değişmez.
        /// </summary>
        Task SendAsync(string subject, string body);
    }
}
