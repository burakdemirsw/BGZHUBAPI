namespace Application.DTOs.Common;

/// <summary>
/// Dosya depolama sağlayıcı ayarları.
/// Provider: 1 = Cloudinary, 2 = AWS S3, 3 = sunucunun diski.
/// </summary>
public sealed class FileStorageSettings
{
    /// <summary>
    /// Aktif dosya depolama sağlayıcısı. 1 = Cloudinary, 2 = AWS S3, 3 = sunucunun diski.
    /// </summary>
    public int Provider { get; set; } = 1;
}
