using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Sms;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Sms
{
    /// <summary>
    /// NetGSM HTTP API'si üzerinden SMS gönderir. Hesap bilgileri şirket bazında
    /// CompanyExtensionSettings'ten okunur: <c>user_name</c>, <c>password</c>, <c>message_header</c>.
    /// </summary>
    public class NetGsmService : INetGsmService
    {
        /// <summary>dbo.ExtensionDefinitions (Code).</summary>
        private const string ProviderCode = "netgsm";

        private const string DefaultBaseUrl = "https://api.netgsm.com.tr";

        /// <summary>NetGSM başarı kodu; yanıt "00 &lt;jobid&gt;" biçimindedir.</summary>
        private const string SuccessCode = "00";

        private readonly IMarketplaceCredentialProvider _credentialProvider;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<NetGsmService> _logger;

        public NetGsmService(
            IMarketplaceCredentialProvider credentialProvider,
            IHttpClientFactory httpClientFactory,
            ILogger<NetGsmService> logger)
        {
            _credentialProvider = credentialProvider;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        /// <summary>
        /// Şirketin NetGSM hesabıyla numaraya mesajı gönderir; hata durumunda exception yerine
        /// başarısız sonuç döner.
        /// </summary>
        public async Task<SmsSendResult> SendSmsAsync(
            Guid companyId,
            string phoneNumber,
            string message,
            CancellationToken cancellationToken = default)
        {
            var normalizedPhone = SmsPhoneNumber.Normalize(phoneNumber);
            if (normalizedPhone is null)
                return new SmsSendResult(false, null, "SMS_PHONE", "Geçerli bir telefon numarası yok.");

            if (string.IsNullOrWhiteSpace(message))
                return new SmsSendResult(false, null, "SMS_MESSAGE", "Gönderilecek mesaj boş.");

            string userName;
            string password;
            string messageHeader;
            string baseUrl;

            try
            {
                var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);

                userName = credentials.Require("user_name");
                password = credentials.Require("password");
                messageHeader = credentials.Require("message_header");
                baseUrl = (credentials.Get("base_url") ?? DefaultBaseUrl).TrimEnd('/');
            }
            catch (Exception ex)
            {
                // Ayar eksikse gönderim yapılamaz; çağıran akış kendi hatasını üretir.
                _logger.LogWarning(ex, "NetGSM ayarları çözümlenemedi. Şirket: {CompanyId}", companyId);
                return new SmsSendResult(false, null, "SMS_SETTING", ex.Message);
            }

            var url = $"{baseUrl}/sms/send/get?usercode={Uri.EscapeDataString(userName)}" +
                      $"&password={Uri.EscapeDataString(password)}" +
                      $"&gsmno={normalizedPhone}" +
                      $"&message={Uri.EscapeDataString(message)}" +
                      $"&msgheader={Uri.EscapeDataString(messageHeader)}";

            try
            {
                var client = _httpClientFactory.CreateClient();
                var response = await client.GetAsync(url, cancellationToken);
                var body = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

                if (!response.IsSuccessStatusCode)
                    return new SmsSendResult(false, null, ((int)response.StatusCode).ToString(), body);

                // Başarılı yanıt "00 <jobid>", hatalı yanıt tek koddur ("20", "30", "40", "70" ...).
                var parts = body.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var code = parts.FirstOrDefault() ?? string.Empty;

                return code == SuccessCode
                    ? new SmsSendResult(true, parts.Skip(1).FirstOrDefault(), null, null)
                    : new SmsSendResult(false, null, code, $"NetGSM gönderimi reddetti: {body}");
            }
            catch (Exception ex)
            {
                // Gönderilemezse çağıran akış kendi kararını verir; burada yutulup loglanır.
                _logger.LogError(ex, "NetGSM SMS gönderilemedi. Numara: {Phone}", normalizedPhone);
                return new SmsSendResult(false, null, "SMS_HTTP", ex.Message);
            }
        }

    }
}
