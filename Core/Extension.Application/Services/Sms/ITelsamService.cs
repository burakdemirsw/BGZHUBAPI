using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;

namespace Extension.Application.Services.Sms
{
    /// <summary>
    /// Telsam üzerinden SMS gönderimi. Hesap bilgileri şirket bazında CompanyExtensionSettings'tedir
    /// (user_name, password, sender); doğrulama kodları OTP ucundan gönderilir.
    /// </summary>
    public interface ITelsamService
    {
        /// <summary>
        /// Tek numaraya OTP SMS'i gönderir. Sağlayıcı reddederse veya ayar yoksa
        /// <see cref="SmsSendResult.IsSuccess"/> false döner; exception fırlatılmaz.
        /// </summary>
        Task<SmsSendResult> SendSmsAsync(
            Guid companyId,
            string phoneNumber,
            string message,
            CancellationToken cancellationToken = default);
    }
}
