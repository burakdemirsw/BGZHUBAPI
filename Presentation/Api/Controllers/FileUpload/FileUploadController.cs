using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Dosya yükleme endpoint'leri.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
public class FileUploadController : ControllerBase
{
    private readonly IFileUploadService _fileUploadService;
    private readonly ILogger<FileUploadController> _logger;

    public FileUploadController(
        IFileUploadService fileUploadService,
        ILogger<FileUploadController> logger)
    {
        _fileUploadService = fileUploadService;
        _logger = logger;
    }

    /// <summary>
    /// Tek dosya yükler.
    /// </summary>
    /// <param name="file">Yüklenecek dosya.</param>
    /// <param name="companyId">Dosyanın ait olduğu şirket ID'si.</param>
    /// <param name="category">Yükleme kategorisi (General, Conversation, Profile, Document).</param>
    /// <param name="subFolderId">Opsiyonel: Alt klasör ID'si (conversationId, userId vb.).</param>
    [HttpPost("upload")]
    [RequestSizeLimit(100_000_000)] // 100 MB
    public async Task<ActionResult<ApiResponse<FileUploadResult>>> UploadAsync(
        IFormFile file,
        [FromQuery] Guid companyId,
        [FromQuery] FileUploadCategory category = FileUploadCategory.General,
        [FromQuery] Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
        {
            return Ok(ApiResponse<FileUploadResult>.Fail("Dosya boş olamaz.", 400));
        }

        await using var stream = file.OpenReadStream();
        var result = await _fileUploadService.UploadFileAsync(
            stream,
            file.FileName,
            file.ContentType,
            companyId,
            category,
            subFolderId,
            ct);

        if (!result.Success)
        {
            return Ok(ApiResponse<FileUploadResult>.Fail(result.Error ?? "Dosya yükleme başarısız.", 400));
        }

        return Ok(ApiResponse<FileUploadResult>.Success(result));
    }

    /// <summary>
    /// Birden fazla dosya yükler.
    /// </summary>
    /// <param name="files">Yüklenecek dosyalar.</param>
    /// <param name="companyId">Dosyaların ait olduğu şirket ID'si.</param>
    /// <param name="category">Yükleme kategorisi.</param>
    /// <param name="subFolderId">Opsiyonel: Alt klasör ID'si.</param>
    [HttpPost("upload-multiple")]
    [RequestSizeLimit(500_000_000)] // 500 MB
    public async Task<ActionResult<ApiResponse<List<FileUploadResult>>>> UploadMultipleAsync(
        List<IFormFile> files,
        [FromQuery] Guid companyId,
        [FromQuery] FileUploadCategory category = FileUploadCategory.General,
        [FromQuery] Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        if (files == null || files.Count == 0)
        {
            return Ok(ApiResponse<List<FileUploadResult>>.Fail("En az bir dosya gerekli.", 400));
        }

        var results = new List<FileUploadResult>();

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();

            await using var stream = file.OpenReadStream();
            var result = await _fileUploadService.UploadFileAsync(
                stream,
                file.FileName,
                file.ContentType,
                companyId,
                category,
                subFolderId,
                ct);

            results.Add(result);
        }

        var successCount = results.Count(r => r.Success);
        var failCount = results.Count - successCount;

        _logger.LogInformation("Toplu dosya yükleme: {Success} başarılı, {Fail} başarısız",
            successCount, failCount);

        return Ok(ApiResponse<List<FileUploadResult>>.Success(results));
    }

    /// <summary>
    /// Base64 encoded dosya yükler.
    /// </summary>
    [HttpPost("upload-base64")]
    public async Task<ActionResult<ApiResponse<FileUploadResult>>> UploadBase64Async(
        [FromBody] Base64UploadRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Base64Data))
        {
            return Ok(ApiResponse<FileUploadResult>.Fail("Base64 verisi boş olamaz.", 400));
        }

        try
        {
            // Base64'ü decode et
            var base64Data = request.Base64Data;

            // "data:image/png;base64," gibi prefix varsa kaldır
            if (base64Data.Contains(','))
            {
                base64Data = base64Data.Split(',')[1];
            }

            var bytes = Convert.FromBase64String(base64Data);
            using var stream = new MemoryStream(bytes);

            var contentType = request.ContentType ?? "application/octet-stream";
            var fileName = request.FileName ?? $"file_{DateTime.Now:yyyyMMddHHmmss}";

            var result = await _fileUploadService.UploadFileAsync(
                stream,
                fileName,
                contentType,
                request.CompanyId,
                request.Category,
                request.SubFolderId,
                ct);

            if (!result.Success)
            {
                return Ok(ApiResponse<FileUploadResult>.Fail(result.Error ?? "Dosya yükleme başarısız.", 400));
            }

            return Ok(ApiResponse<FileUploadResult>.Success(result));
        }
        catch (FormatException)
        {
            return Ok(ApiResponse<FileUploadResult>.Fail("Geçersiz Base64 formatı.", 400));
        }
    }

    /// <summary>
    /// Dosya siler.
    /// </summary>
    /// <param name="fileId">Dosya ID'si.</param>
    [HttpPost("delete/{fileId}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(string fileId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fileId))
        {
            return Ok(ApiResponse<object>.Fail("Dosya ID'si gerekli.", 400));
        }

        try
        {
            await _fileUploadService.DeleteFileAsync(fileId, ct);
            return Ok(ApiResponse<object>.NoContent("Dosya başarıyla silindi."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dosya silme hatası: {FileId}", fileId);
            return Ok(ApiResponse<object>.Fail($"Dosya silme hatası: {ex.Message}", 400));
        }
    }

    /// <summary>
    /// Belirli bir klasör yolundaki dosya URL'lerini getirir.
    /// </summary>
    /// <param name="companyId">Şirket ID'si.</param>
    /// <param name="category">Yükleme kategorisi.</param>
    /// <param name="subFolderId">Opsiyonel: Alt klasör ID'si.</param>
    [HttpGet("folder/files")]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetFolderFilesAsync(
        [FromQuery] Guid companyId,
        [FromQuery] FileUploadCategory category = FileUploadCategory.General,
        [FromQuery] Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        try
        {
            var urls = await _fileUploadService.GetFileUrlsInFolderAsync(companyId, category, subFolderId, ct);
            return Ok(ApiResponse<List<string>>.Success(urls));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Klasör dosyaları getirme hatası: CompanyId={CompanyId}, Category={Category}", companyId, category);
            return Ok(ApiResponse<List<string>>.Fail($"Klasör dosyaları getirme hatası: {ex.Message}", 400));
        }
    }
}

// ══════════════════════════════════════════════════════════════════════════════
// REQUEST DTOs
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Base64 ile dosya yükleme isteği.
/// </summary>
public record Base64UploadRequest(
    string Base64Data,
    Guid CompanyId,
    FileUploadCategory Category = FileUploadCategory.General,
    Guid? SubFolderId = null,
    string? FileName = null,
    string? ContentType = null
);
