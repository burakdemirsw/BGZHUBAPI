using System.Linq;

namespace Ai.Persistance.Concretes.Services.Reports;

internal static class AiReportText
{
    /// <summary>Satır sonu ve denetim karakterlerini boşluğa çevirir; ad, mail konusuna ve dosya adına yazılır.</summary>
    internal static string ToSingleLine(string? text)
        => string.Concat((text ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character)).Trim();
}
