using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;

namespace Extension.Application.Services.Sms
{
    /// <summary>
    /// Şirketin aktif SMS sağlayıcısını seçip gönderimi ona devreder. Çağıran taraf (doğrulama kodu,
    /// bildirim ...) hangi sağlayıcının kullanıldığını bilmez; sağlayıcı şirketin extension kaydından
    /// (kategori <c>sms</c>) çözülür.
    /// </summary>
    public interface ISmsSenderService
    {
        /// <summary>
        /// Numaraya mesajı şirketin aktif SMS sağlayıcısıyla gönderir. Sağlayıcı yoksa veya
        /// gönderim reddedilirse <see cref="SmsSendResult.IsSuccess"/> false döner.
        /// </summary>
        /// <param name="appCode">SMS'i gönderen uygulama (AppCodes); lisansı bittiyse SMS gönderilmez.</param>
        /// <param name="providerCode">
        /// Kullanılacak sağlayıcı kodu (netgsm, telsam ...). Boşsa şirketin aktif SMS extension'ı seçilir.
        /// </param>
        Task<SmsSendResult> SendSmsAsync(
            Guid companyId,
            string appCode,
            string phoneNumber,
            string message,
            string? providerCode = null,
            CancellationToken cancellationToken = default);
    }
}
