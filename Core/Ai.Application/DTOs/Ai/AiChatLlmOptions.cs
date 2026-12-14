namespace Ai.Application.DTOs.Ai;

/// <summary>
/// AI chat akışında kullanılacak LLM sağlayıcı ayarları.
/// </summary>
public sealed class AiChatLlmOptions
{
    /// <summary>
    /// Aktif sağlayıcı. Geçerli değerler: OpenAi, Ollama, Nvidia, Anthropic.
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

    /// <summary>
    /// Claude (Anthropic) ayarları.
    /// </summary>
    public AiChatAnthropicOptions Anthropic { get; set; } = new();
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
/// Claude yedek ayarları. Asıl kaynak SQL'dir (AiProviders → AiProviderSettings/AiModels); bu değerler yalnızca ilgili
/// kayıt DB'de yoksa kullanılır.
/// </summary>
public sealed class AiChatAnthropicOptions
{
    /// <summary>
    /// Sağlayıcıda api_key ayarı yoksa kullanılacak anahtar (sk-ant-...). Repoya yazılmaz; AiChatLlm__Anthropic__ApiKey
    /// ortam değişkeni önerilir.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Sağlayıcıda hiç AiModels kaydı yoksa kullanılacak model.
    /// </summary>
    public string Model { get; set; } = "claude-haiku-5-5";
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
    /// Sağlayıcıda hiç AiModels kaydı yoksa kullanılacak model. Varsayılanı yoktur; boşsa istek gönderilmez.
    /// </summary>
    public string Model { get; set; } = string.Empty;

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
    /// Sağlayıcıda hiç AiModels kaydı yoksa kullanılacak model. Varsayılanı yoktur; boşsa istek gönderilmez.
    /// </summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>
    /// Sağlayıcıda TimeoutSeconds ayarı yoksa kullanılacak HTTP timeout süresi (saniye).
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;
}
