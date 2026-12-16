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

    /// <summary>Graph API sürümü (ör. v25.0).</summary>
    public string GraphApiVersion { get; set; } = "v25.0";
}
