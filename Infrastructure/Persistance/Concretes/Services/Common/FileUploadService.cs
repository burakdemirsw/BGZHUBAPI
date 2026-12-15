using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services;

/// <summary>
/// Cloudinary dosya yükleme servisi. Ayarları veritabanından okur.
/// </summary>
public sealed class FileUploadService : IFileUploadService
{
    private static readonly HttpClient DownloadClient = new();

    private readonly ICloudinarySettingRepository _settingRepository;
    private readonly ILogger<FileUploadService> _logger;

    public FileUploadService(
        ICloudinarySettingRepository settingRepository,
        ILogger<FileUploadService> logger)
    {
        _settingRepository = settingRepository;
        _logger = logger;
    }

    private async Task<Cloudinary> CreateCloudinaryClientAsync()
    {
        var setting = await _settingRepository
            .GetWhere(x => x.IsActive && !x.IsBlocked, tracking: false)
            .FirstOrDefaultAsync();

        if (setting is null)
            throw new InvalidOperationException("Aktif Cloudinary ayarı bulunamadı. Lütfen veritabanına bir CloudinarySetting kaydı ekleyin.");

        var account = new Account(setting.CloudName, setting.ApiKey, setting.ApiSecret);
        var cloudinary = new Cloudinary(account);
        cloudinary.Api.Secure = true;
        return cloudinary;
    }

    /// <inheritdoc />
    public async Task<FileUploadResult> UploadFileAsync(
        Stream stream,
        string fileName,
        string contentType,
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        try
        {
            var cloudinary = await CreateCloudinaryClientAsync();
            var folder = FileUploadPathBuilder.BuildFolderPath(companyId, category, subFolderId);
            var publicId = $"{folder}/{Path.GetFileNameWithoutExtension(fileName)}_{Guid.NewGuid():N}";

            ImageUploadResult? imageResult = null;
            VideoUploadResult? videoResult = null;
            RawUploadResult? rawResult = null;

            // Content type'a göre upload parametreleri
            if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                var uploadParams = new ImageUploadParams
                {
                    File = new FileDescription(fileName, stream),
                    PublicId = publicId,
                    Folder = folder
                };
                imageResult = await cloudinary.UploadAsync(uploadParams, ct);
            }
            else if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            {
                var uploadParams = new VideoUploadParams
                {
                    File = new FileDescription(fileName, stream),
                    PublicId = publicId,
                    Folder = folder
                };
                videoResult = await cloudinary.UploadAsync(uploadParams, ct);
            }
            else
            {
                var uploadParams = new RawUploadParams
                {
                    File = new FileDescription(fileName, stream),
                    PublicId = publicId,
                    Folder = folder
                };
                rawResult = await cloudinary.UploadLargeRawAsync(uploadParams);
            }

            // Sonucu al
            var error = imageResult?.Error ?? videoResult?.Error ?? rawResult?.Error;
            if (error != null)
            {
                _logger.LogError("Cloudinary yükleme hatası: {FileName}, Error: {Error}",
                    fileName, error.Message);
                return CreateFailResult(fileName, error.Message);
            }

            var resultPublicId = imageResult?.PublicId ?? videoResult?.PublicId ?? rawResult?.PublicId;
            var secureUrl = imageResult?.SecureUrl ?? videoResult?.SecureUrl ?? rawResult?.SecureUrl;
            var resultUrl = imageResult?.Url ?? videoResult?.Url ?? rawResult?.Url;
            var bytes = imageResult?.Bytes ?? videoResult?.Bytes ?? rawResult?.Bytes ?? 0;

            var url = secureUrl?.ToString() ?? resultUrl?.ToString();

            _logger.LogInformation("Dosya yüklendi: {FileName}, PublicId: {PublicId}, Url: {Url}",
                fileName, resultPublicId, url);

            return new FileUploadResult(
                Success: true,
                FileId: resultPublicId,
                Url: url,
                ViewUrl: url,
                DownloadUrl: url,
                FileName: fileName,
                ContentType: contentType,
                FileSize: bytes,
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
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        var results = new List<FileUploadResult>();

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var result = await UploadFileAsync(file.Stream, file.FileName, file.ContentType, companyId, category, subFolderId, ct);
            results.Add(result);
        }

        _logger.LogInformation("Toplu dosya yükleme tamamlandı: {Total} dosya, {Success} başarılı",
            files.Count, results.Count(r => r.Success));

        return results;
    }

    /// <inheritdoc />
    public async Task<FileUploadResult> UploadFileFromPathAsync(
        string filePath,
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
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
            return await UploadFileAsync(stream, fileName, contentType, companyId, category, subFolderId, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dosya yükleme hatası (path): {FilePath}", filePath);
            return CreateFailResult(filePath, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<byte[]?> ReadFileAsync(string fileId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);

        // Cloudinary kaydı türüyle birlikte arar; yüklemede resim "image", belge "raw" olarak saklanır.
        var cloudinary = await CreateCloudinaryClientAsync();
        foreach (var resourceType in new[] { ResourceType.Image, ResourceType.Raw })
        {
            var resource = await cloudinary.GetResourceAsync(new GetResourceParams(fileId) { ResourceType = resourceType }, ct);
            if (resource.Error != null || string.IsNullOrEmpty(resource.SecureUrl))
                continue;

            return await DownloadClient.GetByteArrayAsync(resource.SecureUrl, ct);
        }

        return null;
    }

    /// <inheritdoc />
    public async Task DeleteFileAsync(string fileId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);

        var cloudinary = await CreateCloudinaryClientAsync();
        var deleteParams = new DeletionParams(fileId);
        var result = await cloudinary.DestroyAsync(deleteParams);

        if (result.Error != null)
        {
            _logger.LogError("Cloudinary silme hatası: {FileId}, Error: {Error}", fileId, result.Error.Message);
            throw new InvalidOperationException(result.Error.Message);
        }

        _logger.LogInformation("Dosya silindi: {FileId}", fileId);
    }

    /// <inheritdoc />
    public async Task<List<string>> GetFileUrlsInFolderAsync(
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        var folderPath = FileUploadPathBuilder.BuildFolderPath(companyId, category, subFolderId);

        var cloudinary = await CreateCloudinaryClientAsync();
        var result = await cloudinary.Search()
            .Expression($"folder:{folderPath}")
            .MaxResults(100)
            .ExecuteAsync();

        return result.Resources?.Select(r => r.SecureUrl?.ToString() ?? r.Url?.ToString() ?? "").ToList()
               ?? [];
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

