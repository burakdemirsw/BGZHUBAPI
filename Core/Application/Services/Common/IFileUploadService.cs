using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Dosya yükleme servisi interface'i (Google Drive entegrasyonu).
/// </summary>
public interface IFileUploadService
{
    /// <summary>
    /// Stream'den dosya yükler.
    /// </summary>
    /// <param name="stream">Dosya stream'i.</param>
    /// <param name="fileName">Dosya adı.</param>
    /// <param name="contentType">İçerik tipi (MIME type).</param>
    /// <param name="folderId">Google Drive klasör ID'si. Null ise varsayılan klasör kullanılır.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Yüklenen dosyanın public URL'i.</returns>
    Task<FileUploadResult> UploadFileAsync(
        Stream stream,
        string fileName,
        string contentType,
        string? folderId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Birden fazla dosya yükler.
    /// </summary>
    /// <param name="files">Yüklenecek dosyalar (stream, fileName, contentType tuple'ları).</param>
    /// <param name="folderId">Google Drive klasör ID'si. Null ise varsayılan klasör kullanılır.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Yüklenen dosyaların URL'leri.</returns>
    Task<List<FileUploadResult>> UploadFilesAsync(
        List<FileUploadRequest> files,
        string? folderId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Sunucudaki dosya yolundan yükler.
    /// </summary>
    /// <param name="filePath">Sunucudaki dosya yolu.</param>
    /// <param name="folderId">Google Drive klasör ID'si. Null ise varsayılan klasör kullanılır.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Yüklenen dosyanın public URL'i.</returns>
    Task<FileUploadResult> UploadFileFromPathAsync(
        string filePath,
        string? folderId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Dosyayı siler.
    /// </summary>
    /// <param name="fileId">Google Drive dosya ID'si.</param>
    /// <param name="ct">İptal token'ı.</param>
    Task DeleteFileAsync(string fileId, CancellationToken ct = default);

    /// <summary>
    /// Klasördeki dosya URL'lerini getirir.
    /// </summary>
    /// <param name="folderId">Google Drive klasör ID'si.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Dosya URL'leri listesi.</returns>
    Task<List<string>> GetFileUrlsInFolderAsync(string folderId, CancellationToken ct = default);
}

/// <summary>
/// Dosya yükleme isteği.
/// </summary>
public record FileUploadRequest(
    Stream Stream,
    string FileName,
    string ContentType
);

/// <summary>
/// Dosya yükleme sonucu.
/// </summary>
public record FileUploadResult(
    bool Success,
    string? FileId,
    string? Url,
    string? ViewUrl,
    string? DownloadUrl,
    string? FileName,
    string? ContentType,
    long? FileSize,
    string? Error
);
