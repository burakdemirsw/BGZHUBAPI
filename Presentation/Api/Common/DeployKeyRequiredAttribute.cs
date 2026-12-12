using System.Security.Cryptography;
using System.Text;
using Application.DTOs.Common;
using Application.DTOs.Deploy;
using Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Api.Common;

/// <summary>
/// Terminalden yayın (DeployController) uçlarını işaretler: istek, sunucunun appsettings.json'undaki Deploy:Key ile
/// aynı X-Deploy-Key başlığını taşımalıdır. Anahtar yazılmamışsa uçlar kapalıdır (403).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class DeployKeyRequiredAttribute : TypeFilterAttribute
{
    public const string HeaderName = "X-Deploy-Key";

    public DeployKeyRequiredAttribute() : base(typeof(DeployKeyFilter))
    {
    }

    /// <summary>
    /// Ayarlı anahtar geçerli (yazılmış, yeterince uzun) mu.
    /// </summary>
    public static bool IsKeyConfigured(string? expectedKey) =>
        !string.IsNullOrEmpty(expectedKey) && expectedKey.Trim().Length >= DeploySettings.MinimumKeyLength;

    /// <summary>
    /// Gönderilen anahtar ayarlı anahtarla aynı mı; ayarlı anahtar geçersizse false.
    /// </summary>
    // Özetler karşılaştırılır: FixedTimeEquals farklı uzunlukta hemen döner, anahtarın uzunluğu sızmasın
    public static bool IsCorrectKey(string? expectedKey, string actualKey)
    {
        if (!IsKeyConfigured(expectedKey))
            return false;

        byte[] expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expectedKey!.Trim()));
        byte[] actualHash = SHA256.HashData(Encoding.UTF8.GetBytes(actualKey));
        return CryptographicOperations.FixedTimeEquals(expectedHash, actualHash);
    }

    private sealed class DeployKeyFilter : IAuthorizationFilter, IExceptionFilter
    {
        // appsettings.json sunucuda değişince API yeniden başlatılmadan yeni anahtar okunur
        private readonly IOptionsMonitor<DeploySettings> _deploySettings;
        private readonly ILogger<DeployKeyFilter> _logger;

        public DeployKeyFilter(IOptionsMonitor<DeploySettings> deploySettings, ILogger<DeployKeyFilter> logger)
        {
            _deploySettings = deploySettings;
            _logger = logger;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            string? expectedKey = _deploySettings.CurrentValue.Key;
            if (!IsKeyConfigured(expectedKey))
            {
                context.Result = Fail(
                    StatusCodes.Status403Forbidden,
                    $"Yayın bu sunucuda kapalı: appsettings.json'da Deploy:Key yok ya da {DeploySettings.MinimumKeyLength} karakterden kısa.");
                return;
            }

            string actualKey = context.HttpContext.Request.Headers[HeaderName].ToString();
            if (!IsCorrectKey(expectedKey, actualKey))
            {
                context.Result = Fail(StatusCodes.Status401Unauthorized, "Yayın anahtarı (X-Deploy-Key) geçersiz.");
            }
        }

        // ApiResponse hata mesajını taşımaz, genel hata middleware'i de dosya hatalarını ("Access to the path ... is
        // denied") sabit metne çevirir. Yayın aracı sorunu terminalde gösterebilsin diye bu uçların hataları mesajıyla
        // döner; uçlar yayın anahtarıyla korunduğu için mesaj dışarı sızmaz.
        public void OnException(ExceptionContext context)
        {
            _logger.LogError(context.Exception, "Yayın isteği başarısız: {Path}", context.HttpContext.Request.Path);

            AppException? appException = context.Exception as AppException;
            context.Result = Fail(
                appException?.StatusCode ?? StatusCodes.Status500InternalServerError,
                context.Exception.Message,
                appException?.ErrorCode);
            context.ExceptionHandled = true;
        }

        private static ObjectResult Fail(int statusCode, string message, string? errorCode = null) =>
            new(new DeployErrorResponse(statusCode, message, errorCode)) { StatusCode = statusCode };
    }
}
