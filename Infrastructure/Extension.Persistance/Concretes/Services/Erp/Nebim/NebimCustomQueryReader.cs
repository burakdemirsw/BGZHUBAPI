using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Extension.Application.Services.Nebim;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// Özel sorgu araçlarının argümanlarını ve Nebim'in tek satırlık yanıtını okur; alan adlarında büyük / küçük harf ayrılmaz.
/// </summary>
internal static class NebimCustomQueryReader
{
    private const int DisplayNameMaxLength = 120;

    // "vb. hariç" gibi kısaltmalarda bölünmesin diye cümle sonu ancak büyük harf izliyorsa sayılır.
    private static readonly Regex SentenceEnd = new(@"(?<=[.!?])\s+(?=\p{Lu})", RegexOptions.Compiled);

    /// <summary><c>run_custom_query</c> argümanlarındaki sorgu adı; okunamazsa boş.</summary>
    internal static string ReadQueryName(string? argumentsJson)
        => NebimCustomQueryTools.NormalizeName(ReadText(ReadFirstRow(argumentsJson), "Name"));

    /// <summary>Sorgunun açıklamasından sohbette başlık olacak ad: ilk cümle, uzunsa kelime sınırından kısaltılır.</summary>
    internal static string ToDisplayName(string description)
    {
        var sentence = SentenceEnd.Split(description.Trim(), 2)[0].TrimEnd('.');
        if (sentence.Length <= DisplayNameMaxLength)
            return sentence;

        var end = sentence.LastIndexOf(' ', DisplayNameMaxLength);
        return sentence[..(end > 0 ? end : DisplayNameMaxLength)] + "…";
    }

    /// <summary>JSON nesnesi ya da nesne dizisinin ilk satırı; boş ve başka biçimde <c>null</c>.</summary>
    internal static JsonObject? ReadFirstRow(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        return JsonNode.Parse(json) switch
        {
            JsonObject row => row,
            JsonArray rows => rows.OfType<JsonObject>().FirstOrDefault(),
            _ => null
        };
    }

    /// <summary>Alanın metni; boş ve olmayan alanda <c>null</c>.</summary>
    internal static string? ReadText(JsonObject? row, string name)
    {
        var value = row?.FirstOrDefault(column => column.Key.Equals(name, System.StringComparison.OrdinalIgnoreCase)).Value?.ToString().Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
