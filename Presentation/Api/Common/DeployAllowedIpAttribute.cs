using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Application.DTOs.Common;
using Application.DTOs.Deploy;
using Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Api.Common;

/// <summary>
/// Yayın (DeployController) uçlarını yalnız izin verilen IP'lere açar. Liste veritabanındaki dbo.DeployAllowedIps'tir
/// (aktif kayıtlar, her istekte okunur); kayıt yoksa ya da okunamazsa DeploySettings.DefaultAllowedIps geçer.
/// </summary>
// Başka IP'den gelen istek 403 alır, mail ile bildirilir ve IP kalıcı olarak engellenir (dbo.BlockedIps): o IP'den API'ye
// gelen bütün istekler BlockedIpMiddleware'de kesilir. İki durumda yalnız reddedilir, engellenmez: yerel / özel ağ adresi
// (API proxy ya da VPN arkasındaysa herkes bu adresle gelebilir, engel API'yi herkese kapatır) ve doğru yayın anahtarı
// (büyük ihtimalle izinli IP değişmiştir).
// Kontrol yayın anahtarından (DeployKeyRequired) önce çalışır (Order): anahtarsız istek de IP'ye takılıp bildirilir.
// Mailde gönderilmek istenen dosyaların yolları yazar (zip'in içindekiler ya da api-diff listesi), zip diske açılmaz. Aynı
// IP'den 10 dakikada bir mail gider ki istek yağdırılınca mail kotası dolmasın.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class DeployAllowedIpAttribute : TypeFilterAttribute
{
    public DeployAllowedIpAttribute() : base(typeof(DeployAllowedIpFilter))
    {
        Order = -100;
    }

    private sealed class DeployAllowedIpFilter : IAsyncAuthorizationFilter
    {
        private const int MaxListedFileCount = 300;
        private const long MaxJsonBodyBytes = 10 * 1024 * 1024;
        private static readonly TimeSpan RejectedMailInterval = TimeSpan.FromMinutes(10);
        private static readonly ConcurrentDictionary<string, DateTime> LastRejectedMailByIp = new();
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        // Yayın anahtarı appsettings.json'da kalır (Deploy:Key); doğru anahtar gönderen IP engellenmez
        private readonly IOptionsMonitor<DeploySettings> _deploySettings;
        private readonly IDeployAccessService _deployAccessService;
        private readonly IBlockedIpService _blockedIpService;
        private readonly IDeployNotificationService _deployNotificationService;

        public DeployAllowedIpFilter(
            IOptionsMonitor<DeploySettings> deploySettings,
            IDeployAccessService deployAccessService,
            IBlockedIpService blockedIpService,
            IDeployNotificationService deployNotificationService)
        {
            _deploySettings = deploySettings;
            _deployAccessService = deployAccessService;
            _blockedIpService = blockedIpService;
            _deployNotificationService = deployNotificationService;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            HttpContext httpContext = context.HttpContext;
            IPAddress? remoteIp = ClientIp.Get(httpContext);
            if (remoteIp is not null && await IsAllowedAsync(remoteIp))
                return;

            context.Result = new ObjectResult(new DeployErrorResponse(
                StatusCodes.Status403Forbidden,
                $"Yayın bu IP'den kabul edilmiyor: {remoteIp?.ToString() ?? "-"}",
                null))
            {
                StatusCode = StatusCodes.Status403Forbidden
            };

            (bool isBlocked, string blockNote) = await BlockRejectedIpAsync(httpContext, remoteIp);
            await NotifyRejectedAsync(httpContext, remoteIp?.ToString() ?? "-", isBlocked, blockNote);
        }

        private async Task<bool> IsAllowedAsync(IPAddress remoteIp)
        {
            IReadOnlyList<string> allowedIps = await _deployAccessService.GetAllowedIpsAsync();
            return allowedIps.Any(ip => IPAddress.TryParse(ip, out IPAddress? allowedIp) && allowedIp.Equals(remoteIp));
        }

        private async Task<(bool IsBlocked, string Note)> BlockRejectedIpAsync(HttpContext httpContext, IPAddress? remoteIp)
        {
            if (remoteIp is null)
                return (false, "IP okunamadı, engellenmedi.");
            if (ClientIp.IsLocalNetwork(remoteIp))
                return (false, "Yerel / özel ağ adresi, engellenmedi: API bir proxy ya da VPN arkasında olabilir.");
            if (HasCorrectDeployKey(httpContext.Request))
            {
                return (
                    false,
                    "Doğru yayın anahtarı gönderildi, IP engellenmedi. Kendi IP'niz değiştiyse izinli IP'lere ekleyin: "
                        + $"INSERT INTO dbo.DeployAllowedIps (IpAddress, Description) VALUES (N'{remoteIp}', N'...'); "
                        + "değişmediyse anahtar sızmıştır, sunucudaki appsettings.json'da Deploy:Key'i değiştirin.");
            }

            string? blockError = await _blockedIpService.BlockAsync(
                remoteIp.ToString(),
                $"Deploy: {httpContext.Request.Method} {httpContext.Request.Path}");
            return blockError is null
                ? (
                    true,
                    "IP KALICI OLARAK ENGELLENDİ (dbo.BlockedIps): bu IP'den API'ye gelen bütün istekler reddedilir. "
                        + "Engeli kaldırmak için: UPDATE dbo.BlockedIps SET IsActive = 0, UpdatedDate = GETDATE() "
                        + $"WHERE IpAddress = N'{remoteIp}' (en geç 1 dakikada geçerli olur).")
                : (false, $"IP engellenemedi, yalnız reddedildi: {blockError}");
        }

        private async Task NotifyRejectedAsync(HttpContext httpContext, string remoteIp, bool isBlocked, string blockNote)
        {
            // Engellenen IP'nin sonraki istekleri buraya gelmez; engellenmeyenler için mail aralığı korunur
            DateTime now = DateTime.Now;
            if (!isBlocked
                && LastRejectedMailByIp.TryGetValue(remoteIp, out DateTime lastMail)
                && now - lastMail < RejectedMailInterval)
            {
                return;
            }
            LastRejectedMailByIp[remoteIp] = now;

            HttpRequest request = httpContext.Request;
            string body = string.Join(
                "\n",
                $"Sunucu  : {request.Host}",
                $"İstek   : {request.Method} {request.Path}",
                $"IP      : {remoteIp}",
                $"Zaman   : {now:dd.MM.yyyy HH:mm:ss}",
                $"İstemci : {request.Headers.UserAgent}",
                $"Anahtar : {DescribeDeployKey(request)}",
                $"Engel   : {blockNote}",
                "",
                await DescribeSentFilesAsync(request));

            string subject = isBlocked
                ? $"Deploy isteği reddedildi, IP ENGELLENDİ: {request.Host} {request.Path} ({remoteIp})"
                : $"Deploy isteği REDDEDİLDİ: {request.Host} {request.Path} ({remoteIp})";
            await _deployNotificationService.SendAsync(subject, body);
        }

        // Anahtarın kendisi maile yazılmaz; doğru anahtarla başka IP'den gelinmişse anahtar sızmış ya da izinli IP değişmiştir
        private string DescribeDeployKey(HttpRequest request)
        {
            if (request.Headers[DeployKeyRequiredAttribute.HeaderName].ToString().Length == 0)
                return "gönderilmedi";

            return HasCorrectDeployKey(request)
                ? "DOĞRU ANAHTAR gönderildi (IP değişmemişse anahtar sızmıştır, değiştirin)"
                : "yanlış anahtar gönderildi";
        }

        private bool HasCorrectDeployKey(HttpRequest request)
        {
            string sentKey = request.Headers[DeployKeyRequiredAttribute.HeaderName].ToString();
            return sentKey.Length > 0 && DeployKeyRequiredAttribute.IsCorrectKey(_deploySettings.CurrentValue.Key, sentKey);
        }

        // Gönderilmek istenen dosyaların yollarını listeler: publish-client / publish-api'de zip'in içindekiler,
        // api-diff'te dosya listesi. Zip açılıp diske yazılmaz, yalnız içindekilerin listesi okunur.
        private static async Task<string> DescribeSentFilesAsync(HttpRequest request)
        {
            try
            {
                List<string> lines = new();
                if (request.HasFormContentType)
                {
                    IFormCollection form = await request.ReadFormAsync();
                    foreach (KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues> field in form)
                    {
                        string value = field.Value.ToString();
                        lines.Add($"Alan    : {field.Key} = {(value.Length > 200 ? value[..200] + "…" : value)}");
                    }

                    foreach (IFormFile file in form.Files)
                    {
                        lines.Add($"Paket   : {file.FileName} ({file.Length:N0} bayt)");
                        await using Stream stream = file.OpenReadStream();
                        using ZipArchive archive = new(stream, ZipArchiveMode.Read);
                        lines.AddRange(ListFiles(archive.Entries.Select(entry => (entry.FullName, entry.Length))));
                    }
                }
                else if (request.ContentLength is > 0 and <= MaxJsonBodyBytes)
                {
                    ApiDiffRequest? diffRequest =
                        await JsonSerializer.DeserializeAsync<ApiDiffRequest>(request.Body, JsonOptions);
                    lines.AddRange(ListFiles((diffRequest?.Files ?? []).Select(file => (file.Path, file.Size))));
                }

                return lines.Count > 0 ? string.Join("\n", lines) : "Gönderilen dosya yok.";
            }
            catch (Exception ex)
            {
                return $"Gönderilen dosyalar okunamadı: {ex.Message}";
            }
        }

        private static List<string> ListFiles(IEnumerable<(string Path, long Size)> files)
        {
            List<(string Path, long Size)> fileList = files.ToList();
            List<string> lines = new() { $"Dosyalar ({fileList.Count}):" };
            lines.AddRange(fileList.Take(MaxListedFileCount).Select(file => $"  {file.Path}  ({file.Size:N0} bayt)"));
            if (fileList.Count > MaxListedFileCount)
                lines.Add($"  … ve {fileList.Count - MaxListedFileCount} dosya daha");
            return lines;
        }
    }
}
