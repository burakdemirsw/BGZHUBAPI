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
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Sms
{
    /// <summary>
    /// Telsam SMS API'si (<c>POST {base_url}/sms/create</c> — SingleSms). Kimlik doğrulama Basic auth'tur
    /// (base64(kullanıcı:şifre)) — hesap için yalnızca kullanıcı adı ve şifre yeterlidir.
    /// Gönderici adı ayar olarak girilmezse hesabın <c>POST {base_url}/sms/list-sender</c>
    /// listesindeki onaylı başlıktan çözülür.
    /// </summary>
    public class TelsamService : ITelsamService
    {
        /// <summary>dbo.ExtensionDefinitions (Code).</summary>
        private const string ProviderCode = "telsam";

        /// <summary>API 9588 portundan yayınlanır.</summary>
        private const string DefaultBaseUrl = "https://sms.telsam.com.tr:9588";

        /// <summary>Telsam kodlaması: 0 Varsayılan, 1 Türkçe, 2 UTF-8.</summary>
        private const int DefaultEncoding = 0;

        /// <summary>SingleSms tip alanı (sabit).</summary>
        private const int SmsType = 1;

        /// <summary>SingleSms gönderim tipi alanı (sabit).</summary>
        private const int SendingType = 0;

        /// <summary>Paket tanımlayıcı başlık; Telsam en az 5, en çok 50 karakter ister.</summary>
        private const string DefaultPackageTitle = "Dogrulama Kodu";

        /// <summary>Telsam paket başlığı sınırı.</summary>
        private const int MaxPackageTitleLength = 50;

        /// <summary>Telsam gönderici durumu: 0 Beklemede, 1 Onaylı, 2 Reddedildi, 3 Bloklu.</summary>
        private const int ApprovedSenderStatus = 1;

        /// <summary>Hesabın başlık listesi her gönderimde sorgulanmaz.</summary>
        private static readonly TimeSpan SenderCacheDuration = TimeSpan.FromMinutes(30);

        private readonly IMarketplaceCredentialProvider _credentialProvider;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger<TelsamService> _logger;

        public TelsamService(
            IMarketplaceCredentialProvider credentialProvider,
            IHttpClientFactory httpClientFactory,
            IMemoryCache memoryCache,
            ILogger<TelsamService> logger)
        {
            _credentialProvider = credentialProvider;
            _httpClientFactory = httpClientFactory;
            _memoryCache = memoryCache;
            _logger = logger;
        }

        /// <summary>
        /// Şirketin Telsam hesabıyla numaraya tekil SMS gönderir.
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
            string? sender;
            string packageTitle;
            string baseUrl;
            int encoding;

            try
            {
                var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);

                userName = credentials.Require("user_name");
                password = credentials.Require("password");
                sender = credentials.Get("sender");
                packageTitle = NormalizePackageTitle(credentials.Get("title"));
                baseUrl = (credentials.Get("base_url") ?? DefaultBaseUrl).TrimEnd('/');
                encoding = int.TryParse(credentials.Get("encoding"), out var value) ? value : DefaultEncoding;
            }
            catch (Exception ex)
            {
                // Ayar eksikse gönderim yapılamaz; çağıran akış kendi hatasını üretir.
                _logger.LogWarning(ex, "Telsam ayarları çözümlenemedi. Şirket: {CompanyId}", companyId);
                return new SmsSendResult(false, null, "SMS_SETTING", ex.Message);
            }

            var authorization = new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}")));

            if (string.IsNullOrWhiteSpace(sender))
            {
                sender = await ResolveSenderAsync(companyId, userName, baseUrl, authorization, cancellationToken);

                if (string.IsNullOrWhiteSpace(sender))
                    return new SmsSendResult(false, null, "SMS_SETTING", "Telsam hesabında kullanılabilir gönderici adı bulunamadı.");
            }

            var requestUrl = $"{baseUrl}/sms/create";
            var payload = JsonSerializer.Serialize(new
            {
                type = SmsType,
                sendingType = SendingType,
                number = normalizedPhone,
                sender = sender,
                title = packageTitle,
                content = message,
                encoding,
                // Doğrulama kodu ticari ileti değildir; İYS/AHS kontrolüne girmemesi için kapalı gönderilir.
                commercial = false,
                skipAhsQuery = true
            });

            // Sağlayıcıya giden gövde konsola yazılır; kimlik bilgisi (Basic auth header) yazılmaz.
            _logger.LogInformation("Telsam SMS isteği. Adres: {Url} Gövde: {Payload}", requestUrl, payload);

            try
            {
                var client = _httpClientFactory.CreateClient();
                using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };

                request.Headers.Authorization = authorization;

                var response = await client.SendAsync(request, cancellationToken);
                var body = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

                _logger.LogInformation("Telsam SMS yanıtı. Durum: {StatusCode} Gövde: {Body}", (int)response.StatusCode, body);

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
        /// Paket başlığını Telsam sınırlarına (5-50 karakter) çeker; ayar boş veya kısaysa varsayılan kullanılır.
        /// </summary>
        private static string NormalizePackageTitle(string? title)
        {
            var trimmed = title?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.Length < 5)
                return DefaultPackageTitle;

            return trimmed.Length > MaxPackageTitleLength
                ? trimmed.Substring(0, MaxPackageTitleLength)
                : trimmed;
        }

        /// <summary>
        /// Hesabın başlıklarını (<c>POST /sms/list-sender</c>) okuyup onaylı olanı döner.
        /// Ayarda gönderici adı tutulmadığı için sonuç şirket + kullanıcı bazında önbelleklenir.
        /// </summary>
        private async Task<string?> ResolveSenderAsync(
            Guid companyId,
            string userName,
            string baseUrl,
            AuthenticationHeaderValue authorization,
            CancellationToken cancellationToken)
        {
            var cacheKey = $"telsam-sender:{companyId}:{userName}";
            if (_memoryCache.TryGetValue<string>(cacheKey, out var cached) && !string.IsNullOrWhiteSpace(cached))
                return cached;

            try
            {
                var client = _httpClientFactory.CreateClient();
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/sms/list-sender")
                {
                    // Hesapta çok başlık olabilir; ilk sayfa onaylı başlığı bulmak için yeterlidir.
                    Content = JsonContent.Create(new { pageIndex = 0, pageSize = 100 })
                };

                request.Headers.Authorization = authorization;

                var response = await client.SendAsync(request, cancellationToken);
                var body = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

                var sender = ParseSender(body);
                if (!string.IsNullOrWhiteSpace(sender))
                    _memoryCache.Set(cacheKey, sender, SenderCacheDuration);

                return sender;
            }
            catch (Exception ex)
            {
                // Başlık çözümlenemezse gönderim başarısız döner; sohbet/akış hatayı kendi yönetir.
                _logger.LogError(ex, "Telsam gönderici adı listelenemedi. Şirket: {CompanyId}", companyId);
                return null;
            }
        }

        /// <summary>
        /// <c>{ "data": { "list": [ { "title", "status" } ] } }</c> gövdesinden onaylı başlığı seçer;
        /// onaylı yoksa listedeki ilk başlık kullanılır.
        /// </summary>
        private static string? ParseSender(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;

            try
            {
                using var document = JsonDocument.Parse(body);

                if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                    return null;

                if (!data.TryGetProperty("list", out var list) || list.ValueKind != JsonValueKind.Array)
                    return null;

                string? firstTitle = null;

                foreach (var item in list.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                        continue;

                    var title = item.TryGetProperty("title", out var titleValue) ? titleValue.GetString() : null;
                    if (string.IsNullOrWhiteSpace(title))
                        continue;

                    firstTitle ??= title;

                    var status = item.TryGetProperty("status", out var statusValue) && statusValue.TryGetInt32(out var parsed)
                        ? parsed
                        : -1;

                    if (status == ApprovedSenderStatus)
                        return title;
                }

                return firstTitle;
            }
            catch (JsonException)
            {
                return null;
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
