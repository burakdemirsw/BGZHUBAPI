namespace Application.DTOs.Common;

/// <summary>
/// Nebim custom query planner için aktif LLM sağlayıcı ayarları.
/// </summary>
public sealed class LlmPlannerOptions
{
    /// <summary>
    /// Aktif planner sağlayıcısı. Geçerli değerler: OpenAi, SqlCoder.
    /// </summary>
    public string Provider { get; set; } = "OpenAi";

    /// <summary>
    /// SQLCoder başarısız olduğunda OpenAI fallback davranışını açar/kapatır.
    /// </summary>
    public bool EnableFallbackToOpenAi { get; set; } = false;

    /// <summary>
    /// OpenAI planner ayarları.
    /// </summary>
    public LlmPlannerOpenAiOptions OpenAi { get; set; } = new();

    /// <summary>
    /// SQLCoder planner ayarları.
    /// </summary>
    public LlmPlannerSqlCoderOptions SqlCoder { get; set; } = new();
}

/// <summary>
/// OpenAI planner ayarları.
/// </summary>
public sealed class LlmPlannerOpenAiOptions
{
    /// <summary>
    /// Log/telemetry amaçlı model etiketi.
    /// </summary>
    public string Model { get; set; } = "gpt-4.1-mini";
}

/// <summary>
/// Local (Ollama) planner ayarları.
/// </summary>
public sealed class LlmPlannerSqlCoderOptions
{
    /// <summary>
    /// Local planner backend endpoint URL'i. Ollama için önerilen: http://localhost:11434/api/chat
    /// </summary>
    public string? Endpoint { get; set; }

    /// <summary>
    /// Local planner model adı.
    /// </summary>
    public string Model { get; set; } = "qwen2.5:7b";

    /// <summary>
    /// HTTP timeout süresi (saniye).
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// Modelin context penceresi (token). Şema kataloğu prompt'u büyük olduğu için
    /// Ollama varsayılanı (2048) yetersiz kalır ve prompt sessizce kırpılır.
    /// </summary>
    public int NumCtx { get; set; } = 8192;

    /// <summary>
    /// Plan JSON'u için üretilecek maksimum token sayısı.
    /// </summary>
    public int MaxOutputTokens { get; set; } = 1024;
}
