namespace Domain.Enums;

/// <summary>
/// Uygulama ortam modunu belirler. Frontend URL'leri bu değere göre çözümlenir.
/// </summary>
public enum AppEnvironmentMode
{
    /// <summary>Geliştirme ortamı (localhost).</summary>
    Development = 0,

    /// <summary>Üretim ortamı (canlı domain).</summary>
    Production = 1
}
