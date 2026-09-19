namespace Application.DTOs.Common;

/// <summary>
/// AI chat akışında kullanılacak LLM sağlayıcı ayarları.
/// </summary>
public sealed class AiChatLlmOptions
{
    /// <summary>
    /// Aktif sağlayıcı. Geçerli değerler: OpenAi, Ollama, Nvidia.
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

    /// <summary>
    /// NVIDIA NIM ayarları.
    /// </summary>
    public AiChatNvidiaOptions Nvidia { get; set; } = new();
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

/// <summary>
/// NVIDIA NIM yedek ayarları. Asıl kaynak SQL'dir (AiProviders → AiProviderSettings/AiModels);
/// bu değerler yalnızca ilgili kayıt DB'de yoksa kullanılır.
/// </summary>
public sealed class AiChatNvidiaOptions
{
    /// <summary>
    /// Sağlayıcıda ApiUrl ayarı yoksa kullanılacak kök adres; /chat/completions ve /models buna eklenir.
    /// </summary>
    public string BaseUrl { get; set; } = "https://integrate.api.nvidia.com/v1";

    /// <summary>
    /// Sağlayıcıda Api-Key ayarı yoksa kullanılacak anahtar (nvapi-...). Verilecekse user-secrets
    /// veya AiChatLlm__Nvidia__ApiKey ortam değişkeni önerilir.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Sağlayıcıda hiç AiModels kaydı yoksa kullanılacak model.
    /// </summary>
    public string Model { get; set; } = "qwen/qwen3-next-80b-a3b-instruct";

    /// <summary>
    /// Sağlayıcıda TimeoutSeconds ayarı yoksa kullanılacak HTTP timeout süresi (saniye).
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;
}
