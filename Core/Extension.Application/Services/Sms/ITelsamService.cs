using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;

namespace Extension.Application.Services.Sms
{
    /// <summary>
    /// Telsam üzerinden SMS gönderimi. Hesap için yalnızca kullanıcı adı ve şifre yeterlidir
    /// (CompanyExtensionSettings: user_name, password); gönderici adı (sender) girilmezse hesabın
    /// onaylı başlığı sağlayıcıdan çözülür. Gönderim tekil SMS ucundan yapılır.
    /// </summary>
    public interface ITelsamService
    {
        /// <summary>
        /// Tek numaraya SMS gönderir. Sağlayıcı reddederse veya ayar yoksa
        /// <see cref="SmsSendResult.IsSuccess"/> false döner; exception fırlatılmaz.
        /// </summary>
        Task<SmsSendResult> SendSmsAsync(
            Guid companyId,
            string phoneNumber,
            string message,
            CancellationToken cancellationToken = default);
    }
}
