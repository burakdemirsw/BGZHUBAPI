namespace ExternalServices.Ticimax.Models;

/// <summary>
/// Ticimax API konfigürasyon ayarları.
/// </summary>
public class TicimaxSettings
{
    public const string SectionName = "Ticimax";

    /// <summary>
    /// SOAP servis URL'i (örn: https://www.yourdomain.com/Servis/UrunServis.svc)
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Ticimax kullanıcı adı
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// Ticimax şifresi
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// API timeout süresi (saniye)
    /// </summary>
    public int TimeoutSeconds { get; set; } = 60;
}
