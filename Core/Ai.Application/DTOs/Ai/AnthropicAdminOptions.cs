namespace Ai.Application.DTOs.Ai;

/// <summary>
/// Claude kuruluş anahtarı: şirketlere çalışma alanı açar, harcamayı okur ve şirketin isteklerini kendi alanına yazar.
/// Kuruluş yöneticisinin, kapsamı "kuruluş" olan kişisel anahtarıdır (tek alana bağlı anahtar ve sk-ant-admin anahtarı mesaj
/// isteğinde bu işi görmez). Repoya yazılmaz, sunucuda AnthropicAdmin__ApiKey ortam değişkeniyle verilir. Boşsa şirkete özel
/// alan açılamaz, Claude ortak anahtarla çalışmayı sürdürür.
/// </summary>
public sealed class AnthropicAdminOptions
{
    public const string SectionName = "AnthropicAdmin";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.anthropic.com";
    public int TimeoutSeconds { get; set; } = 30;
}
