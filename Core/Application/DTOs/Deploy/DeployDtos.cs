#nullable enable

using System;
using System.Collections.Generic;
using Application.DTOs.ReleaseNote;

namespace Application.DTOs.Deploy;

/// <summary>
/// Yayın aracının (client reposundaki tools/publish) publish klasöründeki bir dosya için gönderdiği özet.
/// </summary>
/// <param name="Path">API klasörüne göre yol, '/' ile (ör. runtimes/win/lib/net10.0/Microsoft.Data.SqlClient.dll).</param>
/// <param name="Size">Bayt cinsinden boyut.</param>
/// <param name="Sha256">Dosyanın SHA-256 özeti (hex).</param>
public record DeployFileHash(string Path, long Size, string Sha256);

/// <summary>
/// API dosyalarını sunucudakilerle karşılaştırma isteği.
/// </summary>
public record ApiDiffRequest(IReadOnlyList<DeployFileHash> Files);

/// <summary>
/// Sunucuda olmayan ya da farklı olan dosyalar.
/// </summary>
/// <param name="ChangedFiles">Gönderilmesi gereken dosyaların yolları.</param>
/// <param name="StartedAt">API sürecinin başlama zamanı (UTC); yayından sonra değişirse API yeniden başlamıştır.</param>
/// <param name="MainAssemblyDate">Sunucudaki Api.dll'in son yazılma zamanı (UTC).</param>
/// <param name="Version">Çalışan API'nin sürümü (ör. 1.0.0.12; version.json'dan derlenir).</param>
public record ApiDiffResponse(
    IReadOnlyList<string> ChangedFiles,
    DateTime StartedAt,
    DateTime? MainAssemblyDate,
    string? Version = null);

/// <summary>
/// API paketinin yazılma sonucu.
/// </summary>
/// <param name="BackupFolderPath">Değişen dosyaların eski hâllerinin taşındığı klasör; yeni dosya yoksa boş.</param>
/// <param name="ReleaseNotes">Paketle gelen sürüm notlarının veritabanına yazılma sonucu; not gelmediyse boş.</param>
/// <param name="ReleaseNoteError">Notlar yazılamadıysa hata (yayın yine de yapılmıştır).</param>
public record PublishApiResponse(
    string ApiFolderPath,
    int WrittenFileCount,
    int SkippedFileCount,
    string? BackupFolderPath,
    long ElapsedMilliseconds,
    ReleaseNoteSyncResult? ReleaseNotes = null,
    string? ReleaseNoteError = null);

/// <summary>
/// Client paketinin yazılma sonucu.
/// </summary>
/// <param name="DeletedFileCount">İki yayın önce gönderilip artık kullanılmayan, silinen dosya sayısı.</param>
/// <param name="ReleaseNotes">Paketle gelen sürüm notlarının veritabanına yazılma sonucu; not gelmediyse boş.</param>
/// <param name="ReleaseNoteError">Notlar yazılamadıysa hata (yayın yine de yapılmıştır).</param>
public record PublishClientResponse(
    string ClientFolderPath,
    int WrittenFileCount,
    int SkippedFileCount,
    int DeletedFileCount,
    long ElapsedMilliseconds,
    ReleaseNoteSyncResult? ReleaseNotes = null,
    string? ReleaseNoteError = null);

/// <summary>
/// Yayın uçlarının hata yanıtı. Yayın aracı mesajı terminalde gösterir.
/// </summary>
public record DeployErrorResponse(int StatusCode, string Message, string? ErrorCode);
