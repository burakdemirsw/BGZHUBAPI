namespace Ai.Application.DTOs.Ai;

/// <summary>
/// AI chat işleme hattının yük altındaki davranışını belirleyen ayarlar.
/// appsettings.json → "AiChatProcessing" bölümünden bağlanır.
/// </summary>
public sealed class AiChatProcessingOptions
{
    public const string SectionName = "AiChatProcessing";

    /// <summary>
    /// Aynı anda işlenebilecek maksimum sohbet turu (HTTP + kuyruk toplamı).
    /// DB bağlantı havuzu ve LLM limitleriyle uyumlu tutulmalıdır.
    /// </summary>
    public int MaxConcurrentChats { get; set; } = 200;

    /// <summary>
    /// Aynı anda açık tutulacak maksimum LLM (OpenAI/Ollama) HTTP çağrısı.
    /// Sağlayıcının rate limit'ini aşmamak için sohbet limitinden düşük olabilir.
    /// </summary>
    public int MaxConcurrentLlmCalls { get; set; } = 100;

    /// <summary>
    /// Kuyruğun tampon kapasitesi. Dolduğunda EnqueueAsync yer açılana kadar bekler (backpressure).
    /// </summary>
    public int QueueCapacity { get; set; } = 10_000;

    /// <summary>
    /// Aynı konuşmadan ardışık mesaj geldiğinde AI çağrısını tetiklemeden önce beklenen süre (saniye).
    /// </summary>
    public int DebounceSeconds { get; set; } = 3;

    /// <summary>
    /// LLM HTTP çağrısı için zaman aşımı (saniye).
    /// </summary>
    public int LlmTimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Modelin internette arayabildiği çağrının zaman aşımı (saniye): tek çağrıda birkaç arama yapıp sayfa okur. Daha uzun
    /// olan zaman aşımı geçerlidir.
    /// </summary>
    public int WebSearchTimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// LLM 429/5xx yanıtlarında aynı model için yapılacak maksimum tekrar deneme sayısı.
    /// </summary>
    public int LlmMaxRetries { get; set; } = 2;

    /// <summary>
    /// AI Sohbet'te tek sorunun harcayabileceği toplam token (önbellekten okunan giriş dahil). Dolunca modele yeni araç
    /// sunulmaz, o ana kadarki sonuçlarla cevap verir. Son cevabın isteği bu sayının üzerine eklenir. 0 ise sınır yoktur.
    /// </summary>
    public int MaxTokensPerQuestion { get; set; } = 250_000;

    /// <summary>
    /// Asistan, model listesi, bilgi tabanı, extension ve sağlayıcı ayarları gibi
    /// nadiren değişen verilerin bellekte tutulma süresi (saniye).
    /// </summary>
    public int ConfigCacheSeconds { get; set; } = 60;

    /// <summary>
    /// Nebim Integrator bağlantı kontrolünün başarılı sonucunun önbellekte tutulma süresi (saniye).
    /// </summary>
    public int NebimConnectionCacheSeconds { get; set; } = 300;
}
