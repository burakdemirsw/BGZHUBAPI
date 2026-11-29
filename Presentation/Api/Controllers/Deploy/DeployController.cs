using Api.Common;
using Api.Common.Models;
using Application.DTOs.Deploy;
using Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Client'ı ve API'yi terminalden yayınlama uçları (client reposunda tools/publish, "yayınla" skill'i).
/// Kullanıcı oturumu (JWT) yoktur; her istek X-Deploy-Key ile doğrulanır. API belgesinde (Scalar) gösterilmez.
/// </summary>
[DeployKeyRequired]
[ApiExplorerSettings(IgnoreApi = true)]
[ApiController]
[Route("api/[controller]")]
public class DeployController : ControllerBase
{
    // API'nin web.config'indeki IIS istek sınırı (maxAllowedContentLength) 100 MB'tır; yayın aracı paketi 95 MB ile sınırlar
    private const long MaxPackageSize = 100L * 1024 * 1024;

    private readonly IClientPublishService _clientPublishService;
    private readonly IApiPublishService _apiPublishService;
    private readonly IHostApplicationLifetime _applicationLifetime;

    public DeployController(
        IClientPublishService clientPublishService,
        IApiPublishService apiPublishService,
        IHostApplicationLifetime applicationLifetime)
    {
        _clientPublishService = clientPublishService;
        _apiPublishService = apiPublishService;
        _applicationLifetime = applicationLifetime;
    }

    /// <summary>
    /// Client paketini (Angular build çıktısının zip'i) client sitesinin klasörüne açar.
    /// </summary>
    [HttpPost("publish-client")]
    [RequestSizeLimit(MaxPackageSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPackageSize)]
    public async Task<ActionResult<ApiResponse<PublishClientResponse>>> PublishClientAsync(
        IFormFile? file,
        [FromForm] string? version)
    {
        await using Stream package = file?.OpenReadStream() ?? Stream.Null;
        var data = await _clientPublishService.PublishClientAsync(package, version);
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
    /// API paketini API'nin kendi klasörüne yazar ve yanıttan sonra API'yi yeniden başlatır.
    /// </summary>
    [HttpPost("publish-api")]
    [RequestSizeLimit(MaxPackageSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPackageSize)]
    public async Task<ActionResult<ApiResponse<PublishApiResponse>>> PublishApiAsync(IFormFile? file)
    {
        await using Stream package = file?.OpenReadStream() ?? Stream.Null;
        var data = await _apiPublishService.PublishApiAsync(package);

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
}
