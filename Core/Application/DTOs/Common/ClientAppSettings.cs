using Domain.Enums;

namespace Application.DTOs.Common;

/// <summary>
/// Frontend istemci uygulama ayarları. appsettings'ten bağlanır.
/// </summary>
public sealed class ClientAppSettings
{
    /// <summary>Aktif ortam modu (Development / Production).</summary>
    public AppEnvironmentMode EnvironmentMode { get; set; }

    /// <summary>Development ortamında kullanılacak frontend base URL.</summary>
    public string DevelopmentBaseUrl { get; set; } = "http://localhost:4200";

    /// <summary>Production ortamında kullanılacak frontend base URL.</summary>
    public string ProductionBaseUrl { get; set; } = "https://sellenticai.com";

    /// <summary>
    /// Aktif ortama göre uygun frontend base URL'sini döndürür.
    /// </summary>
    public string GetBaseUrl() => EnvironmentMode switch
    {
        AppEnvironmentMode.Development => DevelopmentBaseUrl,
        AppEnvironmentMode.Production => ProductionBaseUrl,
        _ => ProductionBaseUrl
    };

    /// <summary>
    /// Belirtilen path için tam frontend URL'sini oluşturur.
    /// </summary>
    public string BuildUrl(string path) => $"{GetBaseUrl().TrimEnd('/')}/{path.TrimStart('/')}";
}
