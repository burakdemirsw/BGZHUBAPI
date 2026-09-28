using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Sms;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Sms
{
    /// <summary>
    /// Telsam SMS API'si (<c>POST {base_url}/sms/create-otp</c>). Kimlik doğrulama Basic auth'tur
    /// (base64(kullanıcı:şifre)). Doğrulama kodu tek numaraya gittiği için OTP ucu kullanılır:
    /// bu uç tek alıcı alır ve tekil paket (pkgID) döner.
    /// </summary>
    public class TelsamService : ITelsamService
    {
        /// <summary>dbo.ExtensionDefinitions (Code).</summary>
        private const string ProviderCode = "telsam";

        /// <summary>API 9588 portundan yayınlanır.</summary>
        private const string DefaultBaseUrl = "https://sms.telsam.com.tr:9588";

        /// <summary>Telsam kodlaması: 0 Varsayılan, 1 Türkçe, 2 UTF-8.</summary>
        private const int DefaultEncoding = 0;

        private readonly IMarketplaceCredentialProvider _credentialProvider;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<TelsamService> _logger;

        public TelsamService(
            IMarketplaceCredentialProvider credentialProvider,
            IHttpClientFactory httpClientFactory,
            ILogger<TelsamService> logger)
        {
            _credentialProvider = credentialProvider;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        /// <summary>
        /// Şirketin Telsam hesabıyla numaraya OTP SMS'i gönderir.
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
            string sender;
            string baseUrl;
            int encoding;

            try
            {
                var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);

                userName = credentials.Require("user_name");
                password = credentials.Require("password");
                sender = credentials.Require("sender");
                baseUrl = (credentials.Get("base_url") ?? DefaultBaseUrl).TrimEnd('/');
                encoding = int.TryParse(credentials.Get("encoding"), out var value) ? value : DefaultEncoding;
            }
            catch (Exception ex)
            {
                // Ayar eksikse gönderim yapılamaz; çağıran akış kendi hatasını üretir.
                _logger.LogWarning(ex, "Telsam ayarları çözümlenemedi. Şirket: {CompanyId}", companyId);
                return new SmsSendResult(false, null, "SMS_SETTING", ex.Message);
            }

            try
            {
                var client = _httpClientFactory.CreateClient();
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/sms/create-otp")
                {
                    Content = JsonContent.Create(new
                    {
                        number = normalizedPhone,
                        sender,
                        content = message,
                        encoding,
                        commercial = false
                    })
                };

                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}")));

                var response = await client.SendAsync(request, cancellationToken);
                var body = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

                return ParseResponse(response.IsSuccessStatusCode, (int)response.StatusCode, body);
            }
            catch (Exception ex)
            {
                // Gönderilemezse çağıran akış kendi kararını verir; burada yutulup loglanır.
                _logger.LogError(ex, "Telsam SMS gönderilemedi. Numara: {Phone}", normalizedPhone);
                return new SmsSendResult(false, null, "SMS_HTTP", ex.Message);
            }
        }

        /// <summary>
        /// Telsam her yanıtı <c>{ "data": { "pkgID": ... }, "err": { "code", "status", "message" } }</c>
        /// biçiminde döner; hata kodu doluysa gönderim başarısızdır.
        /// </summary>
        private static SmsSendResult ParseResponse(bool isHttpSuccess, int statusCode, string body)
        {
            string? errorCode = null;
            string? errorMessage = null;
            string? packageId = null;

            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    using var document = JsonDocument.Parse(body);
                    var root = document.RootElement;

                    if (root.TryGetProperty("err", out var error) && error.ValueKind == JsonValueKind.Object)
                    {
                        errorCode = error.TryGetProperty("code", out var code) ? code.GetString() : null;
                        errorMessage = error.TryGetProperty("message", out var text) ? text.GetString() : null;
                    }

                    if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
                        data.TryGetProperty("pkgID", out var pkgId))
                    {
                        packageId = pkgId.ToString();
                    }
                }
                catch (JsonException)
                {
                    // Beklenmeyen gövde: ham metin hata mesajı olarak döner.
                    errorMessage = body;
                }
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
                return new SmsSendResult(false, null, errorCode, errorMessage ?? body);

            if (!isHttpSuccess)
                return new SmsSendResult(false, null, statusCode.ToString(), errorMessage ?? body);

            return new SmsSendResult(true, packageId, null, null);
        }
    }
}
