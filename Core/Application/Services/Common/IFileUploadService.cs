using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Dosya yükleme kategorileri. Klasör yapısını belirler.
/// Yol formatı: companies/{companyId}/{category}/{subFolderId}
/// </summary>
public enum FileUploadCategory
{
    /// <summary>Genel dosyalar: companies/{companyId}/general</summary>
    General,

    /// <summary>Konuşma dosyaları: companies/{companyId}/conversations/{conversationId}</summary>
    Conversation,

    /// <summary>Profil fotoğrafları: companies/{companyId}/profiles/{userId}</summary>
    Profile,

    /// <summary>Dokümanlar: companies/{companyId}/documents/{subFolderId}</summary>
    Document
}

/// <summary>
/// Dosya yükleme servisi interface'i. Tüm dosyalar companyId bazlı klasör yapısında saklanır.
/// </summary>
public interface IFileUploadService
{
    /// <summary>
    /// Stream'den dosya yükler.
    /// </summary>
    /// <param name="stream">Dosya stream'i.</param>
    /// <param name="fileName">Dosya adı.</param>
    /// <param name="contentType">İçerik tipi (MIME type).</param>
    /// <param name="companyId">Dosyanın ait olduğu şirket ID'si.</param>
    /// <param name="category">Yükleme kategorisi (klasör yapısını belirler).</param>
    /// <param name="subFolderId">Alt klasör ID'si (conversationId, userId vb.). Null ise kategori kök klasörüne yüklenir.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Yüklenen dosyanın sonucu.</returns>
    Task<FileUploadResult> UploadFileAsync(
        Stream stream,
        string fileName,
        string contentType,
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Birden fazla dosya yükler.
    /// </summary>
    /// <param name="files">Yüklenecek dosyalar.</param>
    /// <param name="companyId">Dosyaların ait olduğu şirket ID'si.</param>
    /// <param name="category">Yükleme kategorisi.</param>
    /// <param name="subFolderId">Alt klasör ID'si. Null ise kategori kök klasörüne yüklenir.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Yüklenen dosyaların sonuçları.</returns>
    Task<List<FileUploadResult>> UploadFilesAsync(
        List<FileUploadRequest> files,
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Sunucudaki dosya yolundan yükler.
    /// </summary>
    /// <param name="filePath">Sunucudaki dosya yolu.</param>
    /// <param name="companyId">Dosyanın ait olduğu şirket ID'si.</param>
    /// <param name="category">Yükleme kategorisi.</param>
    /// <param name="subFolderId">Alt klasör ID'si. Null ise kategori kök klasörüne yüklenir.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Yüklenen dosyanın sonucu.</returns>
    Task<FileUploadResult> UploadFileFromPathAsync(
        string filePath,
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Dosyayı siler.
    /// </summary>
    /// <param name="fileId">Dosya ID'si (storage provider'a özgü).</param>
    /// <param name="ct">İptal token'ı.</param>
    Task DeleteFileAsync(string fileId, CancellationToken ct = default);

    /// <summary>
    /// Belirli bir klasör yolundaki dosya URL'lerini getirir.
    /// </summary>
    /// <param name="companyId">Şirket ID'si.</param>
    /// <param name="category">Yükleme kategorisi.</param>
    /// <param name="subFolderId">Alt klasör ID'si. Null ise kategori kök klasörü listelenir.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Dosya URL'leri listesi.</returns>
    Task<List<string>> GetFileUrlsInFolderAsync(
        Guid companyId,
        FileUploadCategory category = FileUploadCategory.General,
        Guid? subFolderId = null,
        CancellationToken ct = default);
}

/// <summary>
/// companyId ve kategori bilgisinden klasör yolu oluşturur.
/// </summary>
public static class FileUploadPathBuilder
{
    /// <summary>
    /// Klasör yolu oluşturur: companies/{companyId}/{category}/{subFolderId}
    /// </summary>
    public static string BuildFolderPath(Guid companyId, FileUploadCategory category, Guid? subFolderId = null)
    {
        var categoryFolder = category switch
        {
            FileUploadCategory.Conversation => "conversations",
            FileUploadCategory.Profile => "profiles",
            FileUploadCategory.Document => "documents",
            _ => "general"
        };

        return subFolderId.HasValue
            ? $"companies/{companyId}/{categoryFolder}/{subFolderId.Value}"
            : $"companies/{companyId}/{categoryFolder}";
    }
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
