using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// dbo.InstagramAppSettings — Meta'daki Instagram uygulamasının webhook ayarı (tek satır, bütün firmalarda ortak). appsettings →
/// "Instagram" boş bırakılan değerde buradan okunur; böylece sunucunun ayar dosyasına girmeden değiştirilir. Firmanın kendi
/// bilgisi (erişim anahtarı) eklenti ayarındadır.
/// </summary>
public class InstagramAppSetting : BaseEntity
{
    /// <summary>Meta panelinde webhook kurulurken yazılan doğrulama anahtarı.</summary>
    public string? WebhookVerifyToken { get; set; }

    /// <summary>Bildirim imzasını doğrulayan gizli anahtarlar, satır başına bir tane (Meta "App secret", "Instagram app secret").</summary>
    public string? AppSecrets { get; set; }
}
