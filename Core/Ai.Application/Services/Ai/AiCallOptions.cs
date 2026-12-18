#nullable enable

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Ai.Application.Services;

/// <summary>AI isteğinin isteğe bağlı kuralları. Ollama ve NVIDIA internette arayamaz, <paramref name="WebSearch"/> onlarda yok sayılır.</summary>
/// <param name="WebSearch">Doluysa model internette arayabilir. Bir sorunun bütün isteklerinde aynı olmalıdır: araç listesi değişirse Claude önceki yanıtlarını reddeder.</param>
/// <param name="IsToolUseClosed">
/// Model araç çağıramaz, elindekilerle cevap verir. Araç listesi yine gönderilir (sağlayıcının önbelleği ve Claude'un düşünme
/// kayıtları geçerli kalır).
/// </param>
/// <param name="Effort">Modelin düşünme seviyesi (low … max). Boşsa ya da model seviye almıyorsa modelin kendi ayarı geçerlidir.</param>
/// <param name="MinTimeoutSeconds">Sağlayıcının zaman aşımı bundan kısaysa bu kadar beklenir.</param>
/// <param name="IsLongAnswer">Cevap uzun bir rapor; düşünme ve cevap için daha çok çıkış token'ı ayrılır.</param>
/// <param name="OnProgress">Verilirse modelin ara cümleleri ve internet aramaları oldukça bildirilir (Claude ve OpenAI).</param>
/// <param name="InitialTools">
/// Sorunun ilk isteğindeki araçlar. Doluysa Claude'a araç listesi olarak bunlar gider; sonradan eklenenler input'taki
/// <see cref="OpenAiInputItem.ToolChange"/> kayıtlarıyla verilir. Diğer sağlayıcılar güncel araç listesini kullanır.
/// </param>
/// <param name="IsThinkingEnabled">
/// false ise model düşünmeden cevaplar (Claude ve OpenAI; düşünmeyi kapatamayan modelde düşünme açık kalır). Bir sorunun bütün
/// isteklerinde aynı olmalıdır.
/// </param>
public sealed record AiCallOptions(
    AiWebSearchLimits? WebSearch = null,
    bool IsToolUseClosed = false,
    string? Effort = null,
    int MinTimeoutSeconds = 0,
    bool IsLongAnswer = false,
    Action<AiModelProgress>? OnProgress = null,
    IReadOnlyList<OpenAiTool>? InitialTools = null,
    bool IsThinkingEnabled = true);

/// <param name="MaxSearches">Tek istekte en fazla arama.</param>
/// <param name="MaxPages">Tek istekte en fazla açılan sayfa; 0 ise sayfa açılmaz, yalnız arama sonuçları okunur.</param>
public sealed record AiWebSearchLimits(int MaxSearches, int MaxPages);

/// <summary>Cevabın dayandığı internet sayfası.</summary>
/// <param name="Number">Cevap metnindeki <c>[1]</c> işaretinin sayısı.</param>
public sealed record AiAnswerSource(
    [property: JsonPropertyName("number")] int Number,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("url")] string Url);
