namespace Ai.Application.DTOs.Ai;

/// <summary>
/// OpenAI yönetim API'si (proje, servis hesabı, harcama). ApiKey bütün OpenAI hesabını yönetir: repoya yazılmaz, sunucuda
/// OpenAiAdmin__ApiKey ortam değişkeniyle verilir. Boşsa şirkete özel anahtar açılamaz, AI ortak anahtarla çalışmayı sürdürür.
/// </summary>
public sealed class OpenAiAdminOptions
{
    public const string SectionName = "OpenAiAdmin";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
    public int TimeoutSeconds { get; set; } = 30;
}
