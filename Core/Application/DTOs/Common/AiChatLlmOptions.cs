namespace Application.DTOs.Common;

/// <summary>
/// AI chat akışında kullanılacak LLM sağlayıcı ayarları.
/// </summary>
public sealed class AiChatLlmOptions
{
    /// <summary>
    /// Aktif sağlayıcı. Geçerli değerler: OpenAi, Ollama.
    /// </summary>
    public string Provider { get; set; } = "OpenAi";

    /// <summary>
    /// OpenAI ayarları.
    /// </summary>
    public AiChatOpenAiOptions OpenAi { get; set; } = new();

    /// <summary>
    /// Local Ollama ayarları.
    /// </summary>
    public AiChatOllamaOptions Ollama { get; set; } = new();
}

/// <summary>
/// OpenAI model ayarları.
/// </summary>
public sealed class AiChatOpenAiOptions
{
    /// <summary>
    /// Kullanılacak OpenAI model adı.
    /// </summary>
    public string Model { get; set; } = "gpt-4.1-mini";
}

/// <summary>
/// Local Ollama endpoint/model ayarları.
/// </summary>
public sealed class AiChatOllamaOptions
{
    /// <summary>
    /// Ollama chat endpoint URL'i. Örn: http://localhost:11434/api/chat
    /// </summary>
    public string Endpoint { get; set; } = "http://localhost:11434/api/chat";

    /// <summary>
    /// Ollama model adı. Örn: qwen2.5:7b, qwen3.8:27b
    /// </summary>
    public string Model { get; set; } = "qwen2.5:7b";

    /// <summary>
    /// HTTP timeout süresi (saniye).
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;
}
