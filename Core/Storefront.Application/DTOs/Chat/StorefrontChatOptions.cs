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
    public string[] PanelOrigins { get; set; } = [];

    /// <summary>AI'a bağlam olarak verilen son mesaj sayısı.</summary>
    public int AssistantHistoryLimit { get; set; } = 20;
    /// <summary>Bir cevapta AI'ın en fazla kaç tur araç (tool) çağırabileceği.</summary>
    public int MaxToolRounds { get; set; } = 4;
    /// <summary>Bir cevapta gösterilecek en fazla ürün kartı.</summary>
    public int MaxProductCards { get; set; } = 4;
    /// <summary>Ürün aramasının AI'a döndüğü en fazla sonuç.</summary>
    public int SearchResultLimit { get; set; } = 8;
    /// <summary>Bilgi Bankası kayıtlarının (talimat + mağaza bilgisi) AI talimatına giren en fazla karakteri.</summary>
    public int MaxKnowledgeLength { get; set; } = 12000;
    /// <summary>Ürün ayrıntısında AI'a verilen ürün açıklamasının en fazla karakteri.</summary>
    public int MaxProductDescriptionLength { get; set; } = 3000;
}
