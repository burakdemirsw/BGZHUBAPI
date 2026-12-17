using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// dbo.InstagramAppSettings — Meta'daki Instagram uygulamasının webhook ve "Instagram ile bağlan" ayarı (tek satır, bütün firmalarda ortak). appsettings →
/// "Instagram" boş bırakılan değerde buradan okunur; böylece sunucunun ayar dosyasına girmeden değiştirilir. Firmanın kendi
/// bilgisi (erişim anahtarı) eklenti ayarındadır.
/// </summary>
public class InstagramAppSetting : BaseEntity
{
    /// <summary>Meta panelinde webhook kurulurken yazılan doğrulama anahtarı.</summary>
    public string? WebhookVerifyToken { get; set; }

    /// <summary>Bildirim imzasını doğrulayan gizli anahtarlar, satır başına bir tane (Meta "App secret", "Instagram app secret").</summary>
    public string? AppSecrets { get; set; }

    /// <summary>
    /// Meta uygulamasının kimliği (App ID). "Instagram ile bağlan" (Facebook Login for Business) penceresi ve kodun anahtara
    /// çevrilmesi bununla yapılır.
    /// </summary>
    public string? AppId { get; set; }

    /// <summary>Meta uygulamasının gizli anahtarı (App secret); "Instagram ile bağlan"da kod anahtara çevrilirken gönderilir.</summary>
    public string? AppSecret { get; set; }

    /// <summary>
    /// Facebook Login for Business yapılandırmasının kimliği (Configuration ID): pencerenin hangi izinleri ve hangi anahtar
    /// türünü (sistem kullanıcısı) isteyeceğini Meta panelindeki bu yapılandırma söyler.
    /// </summary>
    public string? LoginConfigId { get; set; }
}
