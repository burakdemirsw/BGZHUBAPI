using System;
using System.Collections.Generic;
using System.Globalization;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// LLM istemcilerinin okuduğu ayar anahtarları. AiProviderSettingDefinitions / AiModelSettingDefinitions
/// kayıtlarındaki Key bu değerlerle (büyük/küçük harf duyarsız) eşleşmelidir.
/// </summary>
public static class AiSettingKeys
{
    // ── Sağlayıcı bazlı (AiProviderSettings) ──
    public const string ApiKey = "api_key";
    public const string ApiUrl = "api_url";
    public const string TimeoutSeconds = "timeout_seconds";

    /// <summary>Sağlayıcının internet aramasının fiyatı (1.000 arama başına USD).</summary>
    public const string WebSearchPrice = "web_search_price";

    // ── Model bazlı (AiModelSettings) ──
    public const string Temperature = "temperature";
    public const string TopP = "top_p";
    public const string InputTokenLimit = "input_token_limit";
    public const string OutputTokenLimit = "output_token_limit";
    public const string InputPrice = "input_price";
    public const string OutputPrice = "output_price";

    /// <summary>Önbellekten okunan girişin fiyatı (1M token başına USD); boşsa giriş fiyatı sayılır.</summary>
    public const string CachedInputPrice = "cached_input_price";

    /// <summary>Önbelleğe yazılan girişin fiyatı (1M token başına USD); sağlayıcı ayrıca ücretlendirmiyorsa boş bırakılır.</summary>
    public const string CacheWritePrice = "cache_write_price";

    /// <summary>İstem bu token sayısını aşınca istek <see cref="LongPromptMultiplier"/> kat fiyatlanır; boşsa tek tarife.</summary>
    public const string LongPromptThreshold = "long_prompt_threshold";

    /// <summary>Uzun istemde bütün fiyatların katı (ör. 5).</summary>
    public const string LongPromptMultiplier = "long_prompt_multiplier";

    /// <summary>Düşünme (reasoning) modellerinde düşünme seviyesi: none, low, medium, high… Yalnız OpenAI ve Claude isteğine gider; boşsa gönderilmez (model varsayılanı).</summary>
    public const string ReasoningEffort = "reasoning_effort";

    /// <summary>
    /// Key → değer sözlüğünden sağlayıcı bağlantı ayarlarını oluşturur.
    /// </summary>
    public static AiChatProviderSettings ToProviderSettings(IReadOnlyDictionary<string, string> values)
    {
        return new AiChatProviderSettings(
            values.GetValueOrDefault(ApiKey),
            values.GetValueOrDefault(ApiUrl),
            ParseInt(values.GetValueOrDefault(TimeoutSeconds)),
            ParseDecimal(values.GetValueOrDefault(WebSearchPrice)));
    }

    // Panelden "0.70" de "0,70" de girilebilir; tr-TR'de "0.70" binlik ayraçla 70 okunacağından önce invariant denenir.
    public static decimal? ParseDecimal(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return null;

        return decimal.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || decimal.TryParse(rawValue, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
            ? value
            : null;
    }

    public static int? ParseInt(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return null;

        return int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
    }
}
