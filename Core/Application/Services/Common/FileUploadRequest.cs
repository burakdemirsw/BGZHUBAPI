using System.IO;

namespace Application.Services;

/// <summary>
/// Dosya yükleme isteği.
/// </summary>
public record FileUploadRequest(
    Stream Stream,
    string FileName,
    string ContentType
);
