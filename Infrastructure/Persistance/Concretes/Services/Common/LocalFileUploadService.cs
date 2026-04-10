using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Common;

/// <summary>
/// IIS üzerinde public olarak yayınlanan bir klasöre dosya yükleyen servis.
/// wwwroot/uploads altına dosyaları kaydeder ve konfigürasyondaki base URL ile erişim sağlar.
/// </summary>
public sealed class LocalFileUploadService : IFileUploadService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<LocalFileUploadService> _logger;
    private readonly string _uploadRoot;
    private readonly string _baseUrl;

    public LocalFileUploadService(
        IWebHostEnvironment env,
        IConfiguration configuration,
        ILogger<LocalFileUploadService> logger)
    {
        _env = env;
        _logger = logger;

        // Konfigürasyondan özel yol verilmişse onu kullan, yoksa wwwroot/uploads
        var configuredPath = configuration["FileStorage:LocalStorage:BasePath"];
        _uploadRoot = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(_env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot"), "uploads")
            : configuredPath;

        // Public erişim URL'i (IIS site URL'i). Sonda '/' olmamalı.
        var configuredUrl = configuration["FileStorage:LocalStorage:BaseUrl"];
        _baseUrl = string.IsNullOrWhiteSpace(configuredUrl)
            ? "/uploads"
            : configuredUrl.TrimEnd('/');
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
            var folder = FileUploadPathBuilder.BuildFolderPath(companyId, category, subFolderId);
            var uniqueName = $"{Path.GetFileNameWithoutExtension(fileName)}_{Guid.NewGuid():N}{Path.GetExtension(fileName)}";
            var directoryPath = Path.Combine(_uploadRoot, folder);
            var filePath = Path.Combine(directoryPath, uniqueName);

            Directory.CreateDirectory(directoryPath);

            await using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await stream.CopyToAsync(fileStream, ct);

            var url = $"{_baseUrl}/{folder}/{Uri.EscapeDataString(uniqueName)}";
            var fileSize = new FileInfo(filePath).Length;

            _logger.LogInformation("Dosya lokale yüklendi: {FileName}, Path: {FilePath}, Url: {Url}", fileName, filePath, url);

            return new FileUploadResult(
                Success: true,
                FileId: $"{folder}/{uniqueName}",
                Url: url,
                ViewUrl: url,
                DownloadUrl: url,
                FileName: fileName,
                ContentType: contentType,
                FileSize: fileSize,
                Error: null
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lokal dosya yükleme hatası: {FileName}", fileName);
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

        _logger.LogInformation("Toplu lokal dosya yükleme tamamlandı: {Total} dosya, {Success} başarılı",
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
            _logger.LogError(ex, "Lokal dosya yükleme hatası (path): {FilePath}", filePath);
            return CreateFailResult(filePath, ex.Message);
        }
    }

    /// <inheritdoc />
    public Task DeleteFileAsync(string fileId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);

        var filePath = Path.Combine(_uploadRoot, fileId);

        if (!File.Exists(filePath))
        {
            _logger.LogWarning("Silinmek istenen dosya bulunamadı: {FileId}", fileId);
            return Task.CompletedTask;
        }

        try
        {
            File.Delete(filePath);
            _logger.LogInformation("Lokal dosya silindi: {FileId}", fileId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lokal dosya silme hatası: {FileId}", fileId);
            throw new InvalidOperationException($"Lokal dosya silme hatası: {ex.Message}", ex);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<List<string>> GetFileUrlsInFolderAsync(
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        var folderPath = FileUploadPathBuilder.BuildFolderPath(companyId, category, subFolderId);
        var directoryPath = Path.Combine(_uploadRoot, folderPath);

        if (!Directory.Exists(directoryPath))
        {
            return Task.FromResult<List<string>>([]);
        }

        var urls = Directory.EnumerateFiles(directoryPath)
            .Select(f => $"{_baseUrl}/{folderPath}/{Uri.EscapeDataString(Path.GetFileName(f))}")
            .ToList();

        return Task.FromResult(urls);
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
