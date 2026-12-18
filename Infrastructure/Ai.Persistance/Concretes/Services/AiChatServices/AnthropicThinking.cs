#nullable enable

using System;
using System.Linq;
using Ai.Application.DTOs.AiAppAnswer;
using Anthropic.Models.Messages;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Claude modellerinde düşünmenin nasıl kapatıldığı (cevap ayarlarındaki "Düşünme" kapalıyken). Opus 5.5, Fable ve Mythos'ta
/// düşünme kapatılamaz, istek reddedilir; Sonnet 5.5 "between_tools", diğerleri "disabled" ile kapanır. Kapalıyken düzey en
/// fazla <see cref="AiAnswerEfforts.MaxWithoutThinking"/> gider. Burada olmayan yeni model "disabled" ile denenir; reddederse
/// istek düşünmeyle yinelenir (OpenAiClientService).
/// </summary>
internal static class AnthropicThinking
{
    private static readonly string[] AlwaysOnModels = ["claude-opus-5-5", "claude-fable-", "claude-mythos-"];
    private static readonly string[] BetweenToolsModels = ["claude-sonnet-5-5"];

    /// <summary>Düşünmesi kapalı model aracı çağıracağı yerde çağrıyı yazıya dökebiliyor; talimatın sonuna eklenir.</summary>
    public const string OffInstruction =
        "Araç kullanacaksan önce kısa bir cümle yazabilirsin. İstenen işi yapabilecek bir araç yoksa tahmin etme, bunu söyle. "
        + "Cevabına iç ya da sistem XML etiketleri yazma.";

    public static bool CanTurnOff(string? model) => !IsAny(model, AlwaysOnModels);

    /// <summary>Düşünmeyi kapatan ayar; model kapatamıyorsa null (düşünme açık kalır).</summary>
    public static ThinkingConfigParam? OffConfig(string? model)
    {
        if (!CanTurnOff(model))
            return null;
        return IsAny(model, BetweenToolsModels) ? new ThinkingConfigBetweenTools() : new ThinkingConfigDisabled();
    }

    /// <summary>"disabled" düşünme bloklarını okumaz; "between_tools" araç turları arasında blok üretir, onlar geri verilir.</summary>
    public static bool ReadsThinkingBlocks(ThinkingConfigParam? config) => config is null || !config.TryPickDisabled(out _);

    /// <summary>Kapalı düşünmede gönderilecek düzey; boşsa modelin varsayılanı (en fazla "high").</summary>
    public static string? CapEffort(string? effort)
        => AiAnswerEfforts.Find(effort) is null ? effort : AiAnswerEfforts.LowerOf(effort, AiAnswerEfforts.MaxWithoutThinking);

    // Bedrock gibi önekli adlarda da ("anthropic.claude-…") tanınsın
    private static bool IsAny(string? model, string[] names)
        => model is not null && names.Any(name => model.Contains(name, StringComparison.OrdinalIgnoreCase));
}
