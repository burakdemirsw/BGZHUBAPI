namespace Extension.Application.DTOs.Instagram;

/// <summary>
/// appsettings → "Instagram": Meta'daki uygulamanın bilgileri. Bütün firmalar aynı uygulamayı kullanır; firmanın kendi
/// bilgisi (erişim anahtarı) eklenti ayarındadır. Doğrulama anahtarı boşsa ve gizli anahtarlara ek olarak
/// dbo.InstagramAppSettings okunur (sunucunun ayar dosyasına girmeden değiştirilir); ikisinde de yoksa bildirim (webhook)
/// kabul edilmez.
/// </summary>
public sealed class InstagramOptions
{
    public const string SectionName = "Instagram";

    /// <summary>Meta panelinde webhook kurulurken yazılan doğrulama anahtarı (serbest metin).</summary>
    public string WebhookVerifyToken { get; set; } = string.Empty;

    /// <summary>
    /// Bildirimlerin imzasını doğrulayan gizli anahtarlar: Instagram ürünündeki "Instagram app secret" ve gerekirse Meta
    /// uygulamasının "App secret"ı. İmza bunlardan biriyle tutarsa bildirim kabul edilir.
    /// </summary>
    public string[] AppSecrets { get; set; } = [];

    /// <summary>
    /// "Instagram ile bağlan" için Meta uygulamasının kimliği; boşsa dbo.InstagramAppSettings.AppId. Gizli anahtar
    /// (<see cref="AppSecret"/>) ve yapılandırma kimliği (<see cref="LoginConfigId"/>) da aynı kuralla okunur; üçü de yoksa
    /// düğme "ayarlanmamış" hatası verir.
    /// </summary>
    public string AppId { get; set; } = string.Empty;

    /// <summary>Meta uygulamasının gizli anahtarı (App secret); boşsa dbo.InstagramAppSettings.AppSecret.</summary>
    public string AppSecret { get; set; } = string.Empty;

    /// <summary>Facebook Login for Business yapılandırmasının kimliği; boşsa dbo.InstagramAppSettings.LoginConfigId.</summary>
    public string LoginConfigId { get; set; } = string.Empty;

    /// <summary>Graph API sürümü (ör. v25.0).</summary>
    public string GraphApiVersion { get; set; } = "v25.0";

    /// <summary>
    /// Kişinin gönderdiği fotoğraf, video, ses ve dosya en çok bu boyda (MB) kendi sunucumuza indirilir (Instagram'ın adresleri
    /// süreli); büyüğü Instagram'ın adresiyle kalır.
    /// </summary>
    public int MaxStoredMediaMegabytes { get; set; } = 25;
}
