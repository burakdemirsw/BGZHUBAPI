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

    // ── Model bazlı (AiModelSettings) ──
    public const string Temperature = "temperature";
    public const string TopP = "top_p";
    public const string InputTokenLimit = "input_token_limit";
    public const string OutputTokenLimit = "output_token_limit";
    public const string InputPrice = "input_price";
    public const string OutputPrice = "output_price";

    /// <summary>Düşünme (reasoning) modellerinde düşünme seviyesi: none, low, medium, high… Yalnız OpenAI Responses isteğine gider; boşsa gönderilmez (model varsayılanı).</summary>
    public const string ReasoningEffort = "reasoning_effort";

    /// <summary>
    /// Key → değer sözlüğünden sağlayıcı bağlantı ayarlarını oluşturur.
    /// </summary>
    public static AiChatProviderSettings ToProviderSettings(IReadOnlyDictionary<string, string> values)
    {
        return new AiChatProviderSettings(
            values.GetValueOrDefault(ApiKey),
            values.GetValueOrDefault(ApiUrl),
            ParseInt(values.GetValueOrDefault(TimeoutSeconds)));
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
