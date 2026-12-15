using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Common;

/// <summary>
/// AWS S3 dosya yükleme servisi. Ayarları veritabanından okur.
/// </summary>
public sealed class S3FileUploadService : IFileUploadService
{
    private readonly IAwsS3SettingRepository _settingRepository;
    private readonly ILogger<S3FileUploadService> _logger;

    public S3FileUploadService(
        IAwsS3SettingRepository settingRepository,
        ILogger<S3FileUploadService> logger)
    {
        _settingRepository = settingRepository;
        _logger = logger;
    }

    private async Task<(IAmazonS3 client, string bucketName, string region)> CreateS3ClientAsync()
    {
        var setting = await _settingRepository
            .GetWhere(x => x.IsActive && !x.IsBlocked, tracking: false)
            .FirstOrDefaultAsync();

        if (setting is null)
            throw new InvalidOperationException("Aktif AWS S3 ayarı bulunamadı. Lütfen veritabanına bir AwsS3Setting kaydı ekleyin.");

        var credentials = new BasicAWSCredentials(setting.AccessKey, setting.SecretKey);
        var config = new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(setting.Region) };
        var client = new AmazonS3Client(credentials, config);

        return (client, setting.BucketName, setting.Region);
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
            var (s3Client, bucketName, region) = await CreateS3ClientAsync();
            await using var _ = s3Client as IAsyncDisposable;

            var folder = FileUploadPathBuilder.BuildFolderPath(companyId, category, subFolderId);
            var key = $"{folder}/{Path.GetFileNameWithoutExtension(fileName)}_{Guid.NewGuid():N}{Path.GetExtension(fileName)}";

            var request = new PutObjectRequest
            {
                BucketName = bucketName,
                Key = key,
                InputStream = stream,
                ContentType = contentType ?? "application/octet-stream",
                CannedACL = S3CannedACL.PublicRead
            };

            var response = await s3Client.PutObjectAsync(request, ct);

            if (response.HttpStatusCode != System.Net.HttpStatusCode.OK)
            {
                _logger.LogError("S3 yükleme başarısız: {FileName}, StatusCode: {StatusCode}", fileName, response.HttpStatusCode);
                return CreateFailResult(fileName, $"S3 yükleme başarısız. HTTP {response.HttpStatusCode}");
            }

            var url = BuildPublicUrl(bucketName, region, key);

            _logger.LogInformation("Dosya S3'e yüklendi: {FileName}, Key: {Key}, Url: {Url}", fileName, key, url);

            return new FileUploadResult(
                Success: true,
                FileId: key,
                Url: url,
                ViewUrl: url,
                DownloadUrl: url,
                FileName: fileName,
                ContentType: contentType,
                FileSize: stream.CanSeek ? stream.Length : null,
                Error: null
            );
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(ex, "S3 yükleme hatası: {FileName}", fileName);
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

        _logger.LogInformation("Toplu S3 dosya yükleme tamamlandı: {Total} dosya, {Success} başarılı",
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
            _logger.LogError(ex, "S3 dosya yükleme hatası (path): {FilePath}", filePath);
            return CreateFailResult(filePath, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<byte[]?> ReadFileAsync(string fileId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);

        try
        {
            var (s3Client, bucketName, _) = await CreateS3ClientAsync();
            await using var __ = s3Client as IAsyncDisposable;

            using var response = await s3Client.GetObjectAsync(new GetObjectRequest { BucketName = bucketName, Key = fileId }, ct);
            using var buffer = new MemoryStream();
            await response.ResponseStream.CopyToAsync(buffer, ct);
            return buffer.ToArray();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task DeleteFileAsync(string fileId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileId);

        try
        {
            var (s3Client, bucketName, _) = await CreateS3ClientAsync();
            await using var __ = s3Client as IAsyncDisposable;

            var request = new DeleteObjectRequest
            {
                BucketName = bucketName,
                Key = fileId
            };

            var response = await s3Client.DeleteObjectAsync(request, ct);

            if (response.HttpStatusCode != System.Net.HttpStatusCode.NoContent)
            {
                _logger.LogError("S3 silme hatası: {FileId}, StatusCode: {StatusCode}", fileId, response.HttpStatusCode);
                throw new InvalidOperationException($"S3 dosya silme başarısız. HTTP {response.HttpStatusCode}");
            }

            _logger.LogInformation("S3 dosya silindi: {FileId}", fileId);
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(ex, "S3 silme hatası: {FileId}", fileId);
            throw new InvalidOperationException($"S3 silme hatası: {ex.Message}", ex);
        }
    }

    /// <inheritdoc />
    public async Task<List<string>> GetFileUrlsInFolderAsync(
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default)
    {
        var folderPath = FileUploadPathBuilder.BuildFolderPath(companyId, category, subFolderId);

        try
        {
            var (s3Client, bucketName, region) = await CreateS3ClientAsync();
            await using var _ = s3Client as IAsyncDisposable;

            var request = new ListObjectsV2Request
            {
                BucketName = bucketName,
                Prefix = folderPath
            };

            var response = await s3Client.ListObjectsV2Async(request, ct);

            return response.S3Objects
                .Select(obj => BuildPublicUrl(bucketName, region, obj.Key))
                .ToList();
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogError(ex, "S3 klasör listeleme hatası: {FolderPath}", folderPath);
            return [];
        }
    }

    /// <summary>
    /// S3 nesnesi için region bazlı kalıcı public URL oluşturur.
    /// Key içindeki özel karakterler (boşluk vb.) URL-encode edilir.
    /// </summary>
    private static string BuildPublicUrl(string bucketName, string region, string key)
    {
        var encodedKey = string.Join('/', key.Split('/').Select(Uri.EscapeDataString));
        return $"https://{bucketName}.s3.{region}.amazonaws.com/{encodedKey}";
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
