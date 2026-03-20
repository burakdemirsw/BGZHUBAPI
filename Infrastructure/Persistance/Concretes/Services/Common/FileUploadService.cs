using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services;

/// <summary>
/// Google Drive dosya yükleme servisi.
/// </summary>
public sealed class FileUploadService : IFileUploadService
{
    private readonly FileUploadSettings _settings;
    private readonly ILogger<FileUploadService> _logger;
    private DriveService? _driveService;

    public FileUploadService(
        IOptions<FileUploadSettings> settings,
        ILogger<FileUploadService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<FileUploadResult> UploadFileAsync(
        Stream stream,
        string fileName,
        string contentType,
        string? folderId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        try
        {
            var service = await GetDriveServiceAsync(ct);
            var targetFolderId = folderId ?? _settings.DefaultFolderId;

            var driveFile = new Google.Apis.Drive.v3.Data.File
            {
                Name = fileName,
                Parents = string.IsNullOrEmpty(targetFolderId) ? null : [targetFolderId]
            };

            var request = service.Files.Create(driveFile, stream, contentType);
            request.Fields = "id, name, webViewLink, webContentLink, size, mimeType";

            var uploadResult = await request.UploadAsync(ct);
            if (uploadResult.Status != Google.Apis.Upload.UploadStatus.Completed)
            {
                _logger.LogError("Dosya yükleme başarısız: {FileName}, Status: {Status}",
                    fileName, uploadResult.Status);
                return CreateFailResult(fileName, "Dosya yükleme başarısız oldu.");
            }

            var uploadedFile = request.ResponseBody;
            if (uploadedFile == null)
            {
                return CreateFailResult(fileName, "Yanıt alınamadı.");
            }

            // Dosyayı herkese açık yap
            await MakeFilePublicAsync(service, uploadedFile.Id, ct);

            var url = GetPublicUrl(uploadedFile.Id, contentType);

            _logger.LogInformation("Dosya yüklendi: {FileName}, FileId: {FileId}",
                fileName, uploadedFile.Id);

            return new FileUploadResult(
                Success: true,
                FileId: uploadedFile.Id,
                Url: url,
                ViewUrl: uploadedFile.WebViewLink,
                DownloadUrl: uploadedFile.WebContentLink,
                FileName: uploadedFile.Name,
                ContentType: uploadedFile.MimeType,
                FileSize: uploadedFile.Size,
                Error: null
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dosya yükleme hatası: {FileName}", fileName);
            return CreateFailResult(fileName, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<List<FileUploadResult>> UploadFilesAsync(
        List<FileUploadRequest> files,
        string? folderId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        var results = new List<FileUploadResult>();

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var result = await UploadFileAsync(file.Stream, file.FileName, file.ContentType, folderId, ct);
            results.Add(result);
        }

        _logger.LogInformation("Toplu dosya yükleme tamamlandı: {Total} dosya, {Success} başarılı",
            files.Count, results.Count(r => r.Success));

        return results;
    }

    /// <inheritdoc />
    public async Task<FileUploadResult> UploadFileFromPathAsync(
        string filePath,
        string? folderId = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
        {
            return CreateFailResult(filePath, "Dosya bulunamadı.");
        }

        try
        {
            var fileName = Path.GetFileName(filePath);
            var contentType = GetContentType(fileName);

            await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            return await UploadFileAsync(stream, fileName, contentType, folderId, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dosya yükleme hatası (path): {FilePath}", filePath);
            return CreateFailResult(filePath, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task DeleteFileAsync(string fileId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);

        var service = await GetDriveServiceAsync(ct);
        await service.Files.Delete(fileId).ExecuteAsync(ct);

        _logger.LogInformation("Dosya silindi: {FileId}", fileId);
    }

    /// <inheritdoc />
    public async Task<List<string>> GetFileUrlsInFolderAsync(string folderId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderId);

        var service = await GetDriveServiceAsync(ct);

        var request = service.Files.List();
        request.Q = $"'{folderId}' in parents and trashed = false";
        request.Fields = "files(id, mimeType)";

        var response = await request.ExecuteAsync(ct);

        return response.Files
            .Select(f => GetPublicUrl(f.Id, f.MimeType))
            .ToList();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // PRIVATE METHODS
    // ══════════════════════════════════════════════════════════════════════════════

    private async Task<DriveService> GetDriveServiceAsync(CancellationToken ct)
    {
        if (_driveService != null)
        {
            return _driveService;
        }

        GoogleCredential credential;

        if (!string.IsNullOrEmpty(_settings.CredentialJson))
        {
            // JSON string'den credential oluştur
            credential = GoogleCredential
                .FromJson(_settings.CredentialJson)
                .CreateScoped(DriveService.ScopeConstants.DriveFile);
        }
        else if (!string.IsNullOrEmpty(_settings.CredentialFilePath) && File.Exists(_settings.CredentialFilePath))
        {
            // Dosyadan credential oluştur
            await using var stream = new FileStream(_settings.CredentialFilePath, FileMode.Open, FileAccess.Read);
            credential = GoogleCredential
                .FromStream(stream)
                .CreateScoped(DriveService.ScopeConstants.DriveFile);
        }
        else
        {
            throw new InvalidOperationException("Google Drive credential yapılandırması bulunamadı.");
        }

        _driveService = new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = _settings.ApplicationName ?? "AI Message File Upload"
        });

        return _driveService;
    }

    private async Task MakeFilePublicAsync(DriveService service, string fileId, CancellationToken ct)
    {
        var permission = new Google.Apis.Drive.v3.Data.Permission
        {
            Type = "anyone",
            Role = "reader"
        };

        await service.Permissions.Create(permission, fileId).ExecuteAsync(ct);
    }

    private static string GetPublicUrl(string fileId, string? contentType)
    {
        // Görsel dosyalar için direkt embed URL
        if (contentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true)
        {
            return $"https://lh3.googleusercontent.com/d/{fileId}";
        }

        // Video dosyalar için
        if (contentType?.StartsWith("video/", StringComparison.OrdinalIgnoreCase) == true)
        {
            return $"https://drive.google.com/file/d/{fileId}/preview";
        }

        // Diğer dosyalar için view linki
        return $"https://drive.google.com/file/d/{fileId}/view";
    }

    private static FileUploadResult CreateFailResult(string fileName, string error)
    {
        return new FileUploadResult(
            Success: false,
            FileId: null,
            Url: null,
            ViewUrl: null,
            DownloadUrl: null,
            FileName: fileName,
            ContentType: null,
            FileSize: null,
            Error: error
        );
    }

    private static string GetContentType(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".svg" => "image/svg+xml",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".mov" => "video/quicktime",
            ".avi" => "video/x-msvideo",
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".zip" => "application/zip",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }
}

/// <summary>
/// Google Drive dosya yükleme ayarları.
/// </summary>
public class FileUploadSettings
{
    /// <summary>
    /// Google Drive credential JSON string'i.
    /// Environment variable veya appsettings'ten alınabilir.
    /// </summary>
    public string? CredentialJson { get; set; }

    /// <summary>
    /// Google Drive credential dosya yolu.
    /// CredentialJson yoksa bu kullanılır.
    /// </summary>
    public string? CredentialFilePath { get; set; }

    /// <summary>
    /// Varsayılan klasör ID'si.
    /// Yükleme sırasında folderId belirtilmezse bu klasör kullanılır.
    /// </summary>
    public string? DefaultFolderId { get; set; }

    /// <summary>
    /// Uygulama adı (Google API için).
    /// </summary>
    public string? ApplicationName { get; set; }
}
