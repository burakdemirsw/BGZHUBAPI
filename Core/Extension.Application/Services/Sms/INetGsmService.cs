using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;

namespace Extension.Application.Services.Sms
{
    /// <summary>
    /// NetGSM üzerinden SMS gönderimi. Hesap bilgileri şirket bazında CompanyExtensionSettings'tedir
    /// (user_name, password, message_header); çağıran taraf kullanıcı adı/şifre bilmez.
    /// </summary>
    public interface INetGsmService
    {
        /// <summary>
        /// Numaraya mesajı gönderir. Sağlayıcı reddederse veya ayar yoksa
        /// <see cref="SmsSendResult.IsSuccess"/> false döner; exception fırlatılmaz.
        /// </summary>
        Task<SmsSendResult> SendSmsAsync(
            Guid companyId,
            string phoneNumber,
            string message,
            CancellationToken cancellationToken = default);
    }
}
