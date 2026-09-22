namespace Application.Services;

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
