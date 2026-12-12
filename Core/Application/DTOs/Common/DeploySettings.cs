#nullable enable

namespace Application.DTOs.Common;

/// <summary>
/// Client ve API'nin terminalden yayınlanması (DeployController) için sunucu ayarları. appsettings.json'daki
/// "Deploy" bölümünden bağlanır; yayın paketi bu dosyayı hiç değiştirmez, sunucuda elle yazılır.
/// </summary>
public sealed class DeploySettings
{
    public const string SectionName = "Deploy";

    /// <summary>
    /// Yayın anahtarı yazılmamış ya da bundan kısaysa yayın uçları kapalıdır (tahmin edilebilir anahtar kabul edilmez).
    /// </summary>
    public const int MinimumKeyLength = 32;

    /// <summary>
    /// İzinli IP tablosunda (dbo.DeployAllowedIps) aktif kayıt yoksa ya da tablo okunamazsa yayın uçlarına izin verilen
    /// IP. Tablo kurulurken de bu IP eklenir.
    /// </summary>
    public const string DefaultAllowedIps = "46.1.55.247";

    /// <summary>
    /// Yayın isteğinin X-Deploy-Key başlığıyla gönderdiği anahtar. Boşsa yayın uçları bu sunucuda kapalıdır.
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// Client sitesinin fiziksel klasörü (ör. C:\inetpub\wwwroot\hub.raftakip.com).
    /// </summary>
    public string? ClientFolderPath { get; set; }
}
