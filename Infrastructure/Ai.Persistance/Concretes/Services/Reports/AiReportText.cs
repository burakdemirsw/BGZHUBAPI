using System;
using System.Linq;
using Application.Helpers;

namespace Ai.Persistance.Concretes.Services.Reports;

internal static class AiReportText
{
    /// <summary>Satır sonu ve denetim karakterlerini boşluğa çevirir; ad, mail konusuna ve dosya adına yazılır.</summary>
    internal static string ToSingleLine(string? text)
        => string.Concat((text ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character)).Trim();

    /// <summary>Ad karşılaştırması için sözcükler: büyük / küçük harf, Türkçe harf ve noktalama farkı kalmaz.</summary>
    internal static string NormalizeWords(string text)
    {
        var folded = TurkishTextHelper.Normalize(text);
        return string.Join(' ', string.Concat(folded.Select(character => char.IsLetterOrDigit(character) ? character : ' '))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary><see cref="NormalizeWords"/> sonuçları: sözcükler metinde aynı sırayla, bütün olarak geçiyor mu.</summary>
    internal static bool ContainsWords(string text, string words)
        => words.Length > 0 && $" {text} ".Contains($" {words} ", StringComparison.Ordinal);
}
