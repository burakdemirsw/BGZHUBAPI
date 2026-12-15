using Ai.Application.DTOs.KnowledgeBase;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// AI chat turu için gereken, nadiren değişen konfigürasyon verilerini sağlar
/// (asistan, sağlayıcı/model/ayarlar, bilgi tabanı, aktif extension'lar, Nebim erişimi).
/// Implementasyon bu verileri kısa süreli önbellekte tutar; böylece her mesajda
/// aynı sorgular tekrar çalışmaz.
/// </summary>
public interface IAiChatContextService
{
    /// <summary>
    /// Şirketin aktif extension'larını öncelik sırasına göre döner.
    /// </summary>
    Task<IReadOnlyList<AiChatExtensionInfo>> GetActiveExtensionsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Engellenmemiş AI sağlayıcılarını (AiProviders) oluşturulma sırasıyla döner.
    /// </summary>
    Task<IReadOnlyList<AiChatProviderInfo>> GetActiveProvidersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sağlayıcıya ait engellenmemiş modelleri (AiModels) model ayarlarıyla (AiModelSettings) birlikte PriorityOrder sırasıyla döner.
    /// </summary>
    Task<IReadOnlyList<AiChatModelInfo>> GetModelsAsync(Guid aiProviderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sağlayıcının modelleri arasında model koduyla (büyük/küçük harf duyarsız) arar; bulunamazsa null.
    /// </summary>
    Task<AiChatModelInfo?> FindModelAsync(Guid aiProviderId, string? modelCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sağlayıcıya ait aktif model kodlarını öncelik sırasına göre döner; preferredModelId verilirse o model başa alınır.
    /// </summary>
    Task<IReadOnlyList<string>> GetOrderedModelCodesAsync(Guid aiProviderId, Guid? preferredModelId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sağlayıcının bağlantı ayarlarını döner: aktif AiProviderSettingDefinitions için AiProviderSettings değeri,
    /// değer yoksa tanımın DefaultValue'su kullanılır.
    /// </summary>
    Task<AiChatProviderSettings> GetProviderSettingsAsync(Guid aiProviderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tool yetersizlik türü kataloğunu (AiToolGapReasons) döner.
    /// </summary>
    Task<IReadOnlyList<AiChatToolGapReasonInfo>> GetToolGapReasonsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Bilgi bankasından (AI Sohbet uygulaması) şirketin ve genel kayıtların bu eklentide geçen aktif talimatlarını ve
    /// bilgilerini döner. Bilgi bankası değişince bu sunucudaki önbellek hemen yenilenir.
    /// </summary>
    /// <param name="extensionId">Boşsa yalnız eklentiye bağlı olmayan kayıtlar döner.</param>
    Task<AiChatKnowledgeInfo> GetKnowledgeAsync(Guid companyId, Guid? extensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Şirketin Nebim Integrator'a bağlanabildiğini doğrular. Başarılı sonuç kısa süre önbelleklenir.
    /// </summary>
    Task<bool> CanAccessNebimAsync(Guid companyId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Şirkete tanımlı aktif extension özeti.
/// </summary>
/// <param name="Name">Eklentinin ekrandaki adı.</param>
/// <param name="CategoryName">Eklentinin türü, ör. Pazaryeri; yoksa null.</param>
public record AiChatExtensionInfo(
    Guid ExtensionId,
    string Code,
    string? Mention,
    int Priority,
    string Name,
    string? CategoryName);

/// <summary>
/// AI sağlayıcı özeti. Name, AiProviders.FirmDescription'dır; istemci türü bu addan çözülür.
/// </summary>
public record AiChatProviderInfo(
    Guid Id,
    string Name);

/// <summary>
/// AI model özeti. OutputTokenLimit, fiyatlar (1M token başına USD), Temperature/TopP ve ReasoningEffort modelin
/// AiModelSettings değerleridir (output_token_limit, input_price, output_price, temperature, top_p, reasoning_effort,
/// cached_input_price, cache_write_price, long_prompt_threshold, long_prompt_multiplier).
/// </summary>
public record AiChatModelInfo(
    Guid Id,
    string ModelCode,
    int? OutputTokenLimit,
    decimal? InputPrice,
    decimal? OutputPrice,
    decimal? Temperature = null,
    decimal? TopP = null,
    string? ReasoningEffort = null,
    decimal? CachedInputPrice = null,
    decimal? CacheWritePrice = null,
    int? LongPromptThreshold = null,
    decimal? LongPromptMultiplier = null)
{
    /// <summary>İsteğin USD maliyeti; modelin fiyatı tanımlı değilse maliyet bilinmez, null döner.</summary>
    /// <param name="inputTokens">Önbellekten okunan ve önbelleğe yazılanlar dahil bütün giriş token'ı.</param>
    /// <param name="outputTokens">Çıkış token'ı.</param>
    /// <param name="cachedTokens">Girişin önbellekten okunan kısmı; modelin önbellek fiyatı boşsa giriş fiyatından hesaplanır.</param>
    /// <param name="cacheWriteTokens">Girişin önbelleğe yazılan kısmı; modelin yazma fiyatı boşsa giriş fiyatından hesaplanır.</param>
    /// <param name="longestPromptTokens">Sağlayıcı tek istekte modeli birkaç kez çalıştırdıysa (internette arama) en uzun istemin token'ı; boşsa bütün giriş.</param>
    public decimal? CalculateCostUsd(
        int? inputTokens, int? outputTokens, int? cachedTokens = null, int? cacheWriteTokens = null, int? longestPromptTokens = null)
    {
        if (InputPrice is null && OutputPrice is null)
            return null;

        var inputPrice = InputPrice ?? 0;
        var cached = cachedTokens ?? 0;
        var written = cacheWriteTokens ?? 0;
        var uncached = Math.Max((inputTokens ?? 0) - cached - written, 0);

        // Bazı modellerde (ör. Claude Haiku 5.5) sınırı aşan istem bütün kalemleriyle daha yüksek tarifeden ücretlendirilir
        var rate = LongPromptThreshold is { } threshold && (longestPromptTokens ?? inputTokens) > threshold ? LongPromptMultiplier ?? 1 : 1;

        return rate * (uncached * inputPrice
            + cached * (CachedInputPrice ?? inputPrice)
            + written * (CacheWritePrice ?? inputPrice)
            + (outputTokens ?? 0) * (OutputPrice ?? 0)) / 1_000_000m;
    }
}

/// <summary>
/// Tool yetersizlik türü özeti; Code, Domain.Enums.AiToolGapReasonCode değeridir.
/// </summary>
public record AiChatToolGapReasonInfo(
    Guid Id,
    string Code,
    bool IsActive);

/// <summary>
/// Sağlayıcı ayarları (api_key, api_url, timeout_seconds, web_search_price). Önbellekte paylaşıldığı için değişmezdir.
/// </summary>
/// <param name="WebSearchPrice">1.000 internet aramasının USD ücreti.</param>
public record AiChatProviderSettings(
    string? ApiKey = null,
    string? ApiUrl = null,
    int? TimeoutSeconds = null,
    decimal? WebSearchPrice = null)
{
    // Ayar silinmişse arama bedava sayılıp krediden düşülmeden kalmasın
    private const decimal FallbackWebSearchPrice = 10;

    /// <summary>Token maliyetine arama ücretini ekler; hiç arama yapılmadıysa maliyet aynen döner.</summary>
    public decimal? AddWebSearchCost(decimal? tokenCostUsd, int searchCount)
        => searchCount <= 0 ? tokenCostUsd : (tokenCostUsd ?? 0) + searchCount * (WebSearchPrice ?? FallbackWebSearchPrice) / 1000m;
}

/// <summary>
/// Sohbet turunun bilgi bankası kayıtları: platform politikaları, talimatlar (koşullu olanlar dahil) ve bilgiler, AI'a
/// verilecek sırayla.
/// </summary>
public record AiChatKnowledgeInfo(
    IReadOnlyList<KnowledgeBasePromptEntry> Policies,
    IReadOnlyList<KnowledgeBasePromptEntry> Instructions,
    IReadOnlyList<KnowledgeBasePromptEntry> Knowledge);
