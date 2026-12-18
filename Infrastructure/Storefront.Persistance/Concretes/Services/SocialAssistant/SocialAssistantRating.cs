using System;
using System.Collections.Generic;
using System.Linq;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Konuşma sonundaki puan: Instagram'ın hızlı cevap düğmeleri ve müşterinin seçtiği düğmenin puanı. Düğmeye basan müşterinin mesajı
/// düğmenin yazısıdır; puan bu yazıdan okunur (1-5 yıldızda tek rakam da kabul edilir). Yeterli 5, Yetersiz 1 puan sayılır.
/// </summary>
internal static class SocialAssistantRating
{
    public const string Question = "Size yardımcı olabildim mi? Deneyiminizi puanlar mısınız?";
    public const string ThanksText = "Puanınız için teşekkür ederiz.";

    /// <summary>Cevap ancak bu süre içinde gelirse puan sayılır.</summary>
    public static readonly TimeSpan AnswerWindow = TimeSpan.FromHours(24);

    private static readonly IReadOnlyList<SocialQuickReply> Stars =
    [
        new("5 ⭐ Çok iyi", "RATING_5"),
        new("4 ⭐ İyi", "RATING_4"),
        new("3 ⭐ Orta", "RATING_3"),
        new("2 ⭐ Kötü", "RATING_2"),
        new("1 ⭐ Çok kötü", "RATING_1"),
    ];

    private static readonly IReadOnlyList<SocialQuickReply> Helpful =
    [
        new("👍 Yeterli", "RATING_5"),
        new("👎 Yetersiz", "RATING_1"),
    ];

    public static IReadOnlyList<SocialQuickReply> Options(string style)
        => style == SocialAssistantCodes.RatingStyles.Helpful ? Helpful : Stars;

    /// <summary>Müşterinin mesajı puan düğmelerinden biriyse puanı; değilse null.</summary>
    public static byte? Read(string style, string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
            return null;

        var option = Options(style).FirstOrDefault(o => string.Equals(o.Title, value, StringComparison.OrdinalIgnoreCase));
        if (option is not null)
            return byte.Parse(option.Payload["RATING_".Length..]);

        return style == SocialAssistantCodes.RatingStyles.Stars && value.Length == 1 && value[0] is >= '1' and <= '5'
            ? (byte)(value[0] - '0')
            : null;
    }

    public static string Describe(byte score) => $"{score} / 5";
}
