using System.Text.Json;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Deploy;
using Application.DTOs.ReleaseNote;
using Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Client'ı ve API'yi terminalden yayınlama uçları (client reposunda tools/publish, "yayınla" skill'i).
/// Kullanıcı oturumu (JWT) yoktur; istek önce izinli IP (DeployAllowedIp), sonra X-Deploy-Key ile doğrulanır. Her yayın
/// (başarılı ya da başarısız) mail ile bildirilir; paketle gelen sürüm notları dbo.ReleaseNotes'a yazılır. API belgesinde
/// (Scalar) gösterilmez.
/// </summary>
[DeployAllowedIp]
[DeployKeyRequired]
[ApiExplorerSettings(IgnoreApi = true)]
[ApiController]
[Route("api/[controller]")]
public class DeployController : ControllerBase
{
    // API'nin web.config'indeki IIS istek sınırı (maxAllowedContentLength) 100 MB'tır; yayın aracı paketi 95 MB ile sınırlar
    private const long MaxPackageSize = 100L * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IClientPublishService _clientPublishService;
    private readonly IApiPublishService _apiPublishService;
    private readonly IReleaseNoteService _releaseNoteService;
    private readonly IDeployNotificationService _deployNotificationService;
    private readonly IHostApplicationLifetime _applicationLifetime;

    public DeployController(
        IClientPublishService clientPublishService,
        IApiPublishService apiPublishService,
        IReleaseNoteService releaseNoteService,
        IDeployNotificationService deployNotificationService,
        IHostApplicationLifetime applicationLifetime)
    {
        _clientPublishService = clientPublishService;
        _apiPublishService = apiPublishService;
        _releaseNoteService = releaseNoteService;
        _deployNotificationService = deployNotificationService;
        _applicationLifetime = applicationLifetime;
    }

    /// <summary>
    /// Client paketini (Angular build çıktısının zip'i) client sitesinin klasörüne açar; paketle gelen sürüm notlarını
    /// veritabanına yazar.
    /// </summary>
    /// <param name="file">Build çıktısının zip'i.</param>
    /// <param name="version">Gönderilen build'in sürümü (ör. 1.0.0.12).</param>
    /// <param name="releaseNotes">Not dosyaları (v&lt;sürüm&gt;.txt), JSON: [{ "version", "text" }].</param>
    [HttpPost("publish-client")]
    [RequestSizeLimit(MaxPackageSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPackageSize)]
    public async Task<ActionResult<ApiResponse<PublishClientResponse>>> PublishClientAsync(
        IFormFile? file,
        [FromForm] string? version,
        [FromForm] string? releaseNotes)
    {
        await using Stream package = file?.OpenReadStream() ?? Stream.Null;
        PublishClientResponse data;
        try
        {
            data = await _clientPublishService.PublishClientAsync(package, version);
        }
        catch (Exception ex)
        {
            await NotifyPublishAsync("Client", version, false, $"Hata   : {ex.Message}");
            throw;
        }

        (ReleaseNoteSyncResult? notes, string? noteError) = await SyncReleaseNotesAsync(ReleaseNoteTargets.Client, releaseNotes);
        data = data with { ReleaseNotes = notes, ReleaseNoteError = noteError };

        await NotifyPublishAsync(
            "Client",
            version,
            true,
            string.Join(
                "\n",
                $"Klasör : {data.ClientFolderPath}",
                $"Dosya  : {data.WrittenFileCount} yazıldı, {data.DeletedFileCount} silindi, {data.SkippedFileCount} atlandı",
                $"Not    : {DescribeReleaseNotes(notes, noteError)}",
                $"Süre   : {data.ElapsedMilliseconds:N0} ms"));
        return Ok(ApiResponse<PublishClientResponse>.Success(data));
    }

    /// <summary>
    /// Gönderilen dosya özetlerinden API klasöründe olmayan ya da farklı olanları döner.
    /// </summary>
    [HttpPost("api-diff")]
    public async Task<ActionResult<ApiResponse<ApiDiffResponse>>> GetApiDiffAsync([FromBody] ApiDiffRequest request)
    {
        var data = await _apiPublishService.GetChangedFilesAsync(request);
        return Ok(ApiResponse<ApiDiffResponse>.Success(data));
    }

    /// <summary>
    /// API paketini API'nin kendi klasörüne yazar, paketle gelen sürüm notlarını veritabanına yazar ve yanıttan sonra
    /// API'yi yeniden başlatır.
    /// </summary>
    /// <param name="file">Publish klasöründen sunucudakinden farklı dosyaların zip'i.</param>
    /// <param name="version">Gönderilen publish'in sürümü (ör. 1.0.0.12; publish'teki Api.deps.json'dan).</param>
    /// <param name="releaseNotes">Not dosyaları (v&lt;sürüm&gt;.txt), JSON: [{ "version", "text" }].</param>
    [HttpPost("publish-api")]
    [RequestSizeLimit(MaxPackageSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPackageSize)]
    public async Task<ActionResult<ApiResponse<PublishApiResponse>>> PublishApiAsync(
        IFormFile? file,
        [FromForm] string? version,
        [FromForm] string? releaseNotes)
    {
        await using Stream package = file?.OpenReadStream() ?? Stream.Null;
        PublishApiResponse data;
        try
        {
            data = await _apiPublishService.PublishApiAsync(package);
        }
        catch (Exception ex)
        {
            await NotifyPublishAsync("API", version, false, $"Hata   : {ex.Message}");
            throw;
        }

        (ReleaseNoteSyncResult? notes, string? noteError) = await SyncReleaseNotesAsync(ReleaseNoteTargets.Api, releaseNotes);
        data = data with { ReleaseNotes = notes, ReleaseNoteError = noteError };

        // Mail yanıttan önce gönderilir: yanıttan sonra API kapanacağı için sonra gönderilen mail yarıda kalabilir
        await NotifyPublishAsync(
            "API",
            version,
            true,
            string.Join(
                "\n",
                $"Klasör : {data.ApiFolderPath}",
                $"Dosya  : {data.WrittenFileCount} yazıldı, {data.SkippedFileCount} atlandı",
                $"Yedek  : {data.BackupFolderPath ?? "-"}",
                $"Not    : {DescribeReleaseNotes(notes, noteError)}",
                $"Süre   : {data.ElapsedMilliseconds:N0} ms",
                "API yanıttan sonra yeniden başlar."));

        // Yeni DLL'ler süreç yeniden başlayınca yüklenir: yanıt gönderildikten sonra API kapanır, IIS sonraki istekte
        // API'yi yeni dosyalarla açar
        Response.OnCompleted(() =>
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
                _applicationLifetime.StopApplication();
            });
            return Task.CompletedTask;
        });
        return Ok(ApiResponse<PublishApiResponse>.Success(data));
    }

    // Notlar yayından sonra yazılır; yazılamazlarsa yayın geri alınmaz, hata yanıtta ve mailde görünür
    private async Task<(ReleaseNoteSyncResult? Result, string? Error)> SyncReleaseNotesAsync(string target, string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (null, null);

        try
        {
            List<DeployReleaseNote> notes = JsonSerializer.Deserialize<List<DeployReleaseNote>>(json, JsonOptions) ?? new();
            return (await _releaseNoteService.SyncFromDeployAsync(target, notes), null);
        }
        catch (Exception ex)
        {
            return (null, ex.InnerException?.Message ?? ex.Message);
        }
    }

    private static string DescribeReleaseNotes(ReleaseNoteSyncResult? result, string? error) =>
        error is not null
            ? $"YAZILAMADI: {error}"
            : result is null
                ? "gönderilmedi"
                : $"{result.InsertedCount} eklendi, {result.UpdatedCount} güncellendi, {result.KeptCount} panelden düzeltildiği için korundu";

    // Her yayın (izin verilen IP'den de olsa) başarılı ya da başarısız mail ile bildirilir
    private Task NotifyPublishAsync(string target, string? version, bool isSucceeded, string details)
    {
        string host = Request.Host.ToString();
        string label = $"{target} v{(string.IsNullOrWhiteSpace(version) ? "-" : version)}";
        string subject = $"{(isSucceeded ? "Yayın yapıldı" : "Yayın BAŞARISIZ")}: {host} {label}";
        string body = string.Join(
            "\n",
            $"Sunucu : {host}",
            $"Yayın  : {label}",
            $"IP     : {ClientIp.Get(HttpContext)?.ToString() ?? "-"}",
            $"Zaman  : {DateTime.Now:dd.MM.yyyy HH:mm:ss}",
            $"İstemci: {Request.Headers.UserAgent}",
            "",
            details);
        return _deployNotificationService.SendAsync(subject, body);
    }
}
