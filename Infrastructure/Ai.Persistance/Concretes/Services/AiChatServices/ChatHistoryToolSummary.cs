using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Önceki soruların araç sonuçlarından cevaba eklenen kısa özet ("ticimax_get_orders {…} → 19 kayıt, devamı yok"). Araç
/// kayıtları geçmişe yalnız son sorudan girer; dayanağını göremeyen model önceki cevabındaki doğru sayıyı doğrulanmamış
/// sanıp geri alıyordu. Kayıt sayısı olmayan sonuç (araç yükleme, kaynak açma) özetlenmez, hata yazılır.
/// </summary>
internal static class ChatHistoryToolSummary
{
    /// <summary>Okunan sonuç metninin başı: zarfın sayı alanları ve sarılı listenin sayfa bilgisi baştadır.</summary>
    internal const int OutputHeadLength = 600;

    /// <summary>Okunan argüman metninin başı.</summary>
    internal const int ArgsHeadLength = 300;

    private const int MaxArgsLength = 200;
    private const int MaxErrorLength = 150;
    private const int MaxLinesPerAnswer = 8;

    private static readonly Regex RowCountRegex = new("\"rowCount\":(\\d+)", RegexOptions.CultureInvariant);
    private static readonly Regex TotalCountRegex = new("\"totalCount\":(\\d+)", RegexOptions.CultureInvariant);
    private static readonly Regex HasMoreRegex = new("\"hasMore\":(true|false)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex FailedRegex = new("^\\s*\\{\\s*\"success\"\\s*:\\s*false", RegexOptions.CultureInvariant);
    private static readonly Regex ErrorRegex = new("\"error\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)", RegexOptions.CultureInvariant);

    /// <summary>Özet satırı ve ait olduğu araç sonucunun zamanı.</summary>
    internal sealed record Line(DateTime CreatedDate, string Text);

    /// <summary>
    /// Araç çağrılarını sonuçlarıyla eşleyip özet satırlarını üretir (eskiden yeniye). Eşleme araç adına göre sıradır:
    /// aynı turda paralel çağrılar da önce çağrı, sonra sonuç olarak yazılır.
    /// </summary>
    /// <param name="records">Eskiden yeniye araç çağrıları ve sonuçları; metinler kısaltılmış olabilir.</param>
    internal static List<Line> Summarize(IEnumerable<ChatHistoryItem> records)
    {
        var pendingCalls = new Dictionary<string, Queue<string?>>(StringComparer.OrdinalIgnoreCase);
        var lines = new List<Line>();

        foreach (var record in records)
        {
            var toolName = record.ToolName ?? string.Empty;

            if (record.ItemType == ChatHistoryItemType.FunctionCall)
            {
                if (!pendingCalls.TryGetValue(toolName, out var queue))
                    pendingCalls[toolName] = queue = new Queue<string?>();
                queue.Enqueue(record.ToolArgs);
                continue;
            }

            if (record.ItemType != ChatHistoryItemType.FunctionCallOutput)
                continue;

            var args = pendingCalls.TryGetValue(toolName, out var calls) && calls.Count > 0 ? calls.Dequeue() : null;
            if (Describe(toolName, args, record.MessageText) is { } text)
                lines.Add(new Line(record.CreatedDate, text));
        }

        return lines;
    }

    /// <summary>Cevabın sonuna eklenecek metin; satır yoksa <c>null</c>.</summary>
    internal static string? Format(IReadOnlyCollection<string> lines)
        => lines.Count == 0
            ? null
            : "(Bu cevap için çalışan araçlar: " + string.Join("; ", lines.Take(MaxLinesPerAnswer))
                + (lines.Count > MaxLinesPerAnswer ? $"; +{lines.Count - MaxLinesPerAnswer} araç daha" : string.Empty) + ")";

    private static string? Describe(string toolName, string? args, string? output)
    {
        if (string.IsNullOrWhiteSpace(toolName) || string.IsNullOrWhiteSpace(output))
            return null;

        var call = $"{toolName} {Shorten(args, MaxArgsLength)}".TrimEnd();

        if (FailedRegex.IsMatch(output))
        {
            var error = ErrorRegex.Match(output) is { Success: true } match ? Shorten(Unescape(match.Groups[1].Value), MaxErrorLength) : null;
            return $"{call} → hata{(error is null ? string.Empty : ": " + error)}";
        }

        var totalCount = ReadInt(TotalCountRegex, output);
        var rowCount = ReadInt(RowCountRegex, output);
        if (totalCount is null && rowCount is null)
            return null;

        var result = totalCount is { } total
            ? $"toplam {total} kayıt" + (rowCount is { } page && page != total ? $" (bu sayfada {page})" : string.Empty)
            : $"{rowCount} kayıt";

        var hasMore = HasMoreRegex.Match(output) is { Success: true } more ? (bool?)string.Equals(more.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase) : null;
        result += hasMore switch
        {
            true when totalCount is null => ", devamı var (toplam bilinmiyor)",
            true => ", devamı var",
            false => ", devamı yok",
            null => string.Empty
        };

        return $"{call} → {result}";
    }

    private static int? ReadInt(Regex regex, string text)
        => regex.Match(text) is { Success: true } match && int.TryParse(match.Groups[1].Value, out var value) ? value : null;

    private static string? Shorten(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength] + "…";
    }

    /// <summary>JSON metnindeki kaçışları (ı gibi) açar; kesik metinde olduğu gibi bırakır.</summary>
    private static string Unescape(string escaped)
    {
        try
        {
            return JsonSerializer.Deserialize<string>($"\"{escaped}\"") ?? escaped;
        }
        catch (JsonException)
        {
            return escaped;
        }
    }
}
