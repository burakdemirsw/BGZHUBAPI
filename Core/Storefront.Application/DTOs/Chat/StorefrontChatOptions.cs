using System;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Müşteriye açık sohbetin sınırları; appsettings → "StorefrontChat" (verilmeyen değer varsayılanda kalır).
/// <see cref="PanelOrigins"/> kayıt sırasında Cors:AllowedOrigins'ten doldurulur: panelin kendi adresinden
/// yapılan önizleme izinli domain listesine bakılmadan kabul edilir.
/// </summary>
public class StorefrontChatOptions
{
    public const string SectionName = "StorefrontChat";

    public int SessionLifetimeDays { get; set; } = 30;
    public int MaxMessageLength { get; set; } = 1000;
    /// <summary>Oturumda ziyaretçi mesajı + kart düğmesi işlemi sınırı.</summary>
    public int MaxMessagesPerSession { get; set; } = 300;
    public int HistoryLimit { get; set; } = 50;
    /// <summary>Ziyaretçinin gönderdiği fotoğrafın en büyük boyutu (bayt).</summary>
    public int MaxPhotoBytes { get; set; } = 6 * 1024 * 1024;
    /// <summary>Fotoğrafın saklanan kopyasının uzun kenarı (piksel); büyük fotoğraf küçültülür.</summary>
    public int PhotoMaxDimension { get; set; } = 1280;
    /// <summary>Bir oturumda gönderilebilecek fotoğraf sayısı.</summary>
    public int MaxPhotosPerSession { get; set; } = 20;
    /// <summary>Temsilcinin panelden gönderdiği dosyanın en büyük boyutu (bayt).</summary>
    public int MaxAttachmentBytes { get; set; } = 25 * 1024 * 1024;
    /// <summary>Temsilcinin gönderdiği fotoğrafın saklanan kopyasının uzun kenarı (piksel).</summary>
    public int AttachmentImageMaxDimension { get; set; } = 2048;
    /// <summary>Sesli mesajın en uzun süresi (saniye); widget ve panel bu süre dolunca kaydı durdurur.</summary>
    public int MaxVoiceSeconds { get; set; } = 120;
    /// <summary>Sesli mesajın en büyük boyutu (bayt).</summary>
    public int MaxVoiceBytes { get; set; } = 6 * 1024 * 1024;
    /// <summary>Bir oturumda ziyaretçinin gönderebileceği sesli mesaj sayısı.</summary>
    public int MaxVoicesPerSession { get; set; } = 30;
    public string[] PanelOrigins { get; set; } = [];
    /// <summary>
    /// Müşteriye açık sayfaların (sipariş takip) adresi. İstek mağazanın sitesinden geldiği için adres isteğin kaynağından
    /// çözülemez.
    /// </summary>
    public string ClientBaseUrl { get; set; } = "https://hub.raftakip.com";
    /// <summary>API'nin internetteki adresi: PayTR'nin ödeme bildirimi ve ödemeden dönüş sayfası bu adrestedir.</summary>
    public string ApiBaseUrl { get; set; } = "https://hubapi.raftakip.com";
    /// <summary>Kartla ödeme formunun açık kalacağı süre (dakika).</summary>
    public int PaymentFormMinutes { get; set; } = 30;

    /// <summary>AI'a bağlam olarak verilen son mesaj sayısı.</summary>
    public int AssistantHistoryLimit { get; set; } = 20;
    /// <summary>Bir cevapta AI'ın en fazla kaç tur araç (tool) çağırabileceği.</summary>
    public int MaxToolRounds { get; set; } = 4;
    /// <summary>Bir cevapta gösterilecek en fazla ürün kartı.</summary>
    public int MaxProductCards { get; set; } = 4;
    /// <summary>Ürün aramasının AI'a döndüğü en fazla sonuç.</summary>
    public int SearchResultLimit { get; set; } = 8;
    /// <summary>Bilgi Bankası kayıtlarının (talimat + mağaza bilgisi) AI talimatına giren en fazla karakteri.</summary>
    public int MaxKnowledgeLength { get; set; } = 30000;
    /// <summary>Ürün ayrıntısında AI'a verilen ürün açıklamasının en fazla karakteri.</summary>
    public int MaxProductDescriptionLength { get; set; } = 3000;
    /// <summary>
    /// Beden önerisinde ürünün bir bedeni ile sonraki bedeni arasındaki çevre farkı (cm). Açıklamada yalnız tek bedenin ölçüsü
    /// yazdığı için diğer bedenler bununla hesaplanır.
    /// </summary>
    public double SizeStepCm { get; set; } = 2;
}
