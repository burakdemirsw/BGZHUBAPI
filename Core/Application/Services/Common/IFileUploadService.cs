using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services;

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
    /// Dosyanın içeriğini okur.
    /// </summary>
    /// <param name="fileId">Yüklemede dönen dosya kimliği.</param>
    /// <param name="ct">İptal token'ı.</param>
    /// <returns>Dosyanın baytları; dosya yoksa null.</returns>
    Task<byte[]?> ReadFileAsync(string fileId, CancellationToken ct = default);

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
