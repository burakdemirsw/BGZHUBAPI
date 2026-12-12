using System;
using System.Text.Json;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Excel satırının kaynağı: kayıt (ör. sipariş) ve varsa alt satırı (ör. siparişin ürünü).
/// Yollar sırayla denenir, ilk dolu değer alınır; <c>a+b</c> alanları boşlukla birleştirir.
/// <list type="bullet">
/// <item><c>line:ad</c> alt satırdan, kaydın alt satır listesi yoksa kaydın kendisinden okunur.</item>
/// <item><c>sub:ad</c> yalnız alt satırdan okunur.</item>
/// <item>Öneksiz yol kayıttan okunur.</item>
/// </list>
/// </summary>
/// <param name="Line">Alt satır; kayıtta hiç yoksa null.</param>
/// <param name="HasLineList">Kayıt alt satır listesi taşıyor (boş olabilir).</param>
/// <param name="IsFirstLine">Kaydın ilk satırı; kayda ait toplam yalnız burada yazılır.</param>
internal sealed record ExportRow(ExportNode Record, ExportNode? Line, bool HasLineList, bool IsFirstLine)
{
    private const string LinePrefix = "line:";
    private const string SubPrefix = "sub:";

    internal string? Text(params string[] paths)
    {
        foreach (var path in paths)
        {
            if (ReadJoinedText(path) is { } text)
                return text;
        }

        return null;
    }

    internal decimal? Number(params string[] paths) => ReadValue(paths, ExportValueReader.ReadNumber);

    /// <summary>Tarih ve saati ayrı alanlarda gelen kayıtta yol <c>tarih+saat</c> yazılır.</summary>
    internal DateTime? Date(params string[] paths)
    {
        foreach (var path in paths)
        {
            var date = path.Contains('+')
                ? ExportValueReader.ParseDate(ReadJoinedText(path))
                : ReadValue([path], value => ExportValueReader.ReadDate(value));

            if (date is not null)
                return date;
        }

        return null;
    }

    /// <summary>Sayısal tarihi Türkiye saatinin milisaniye karşılığı olan alan (bkz. <see cref="ExportValueReader.ReadDate"/>).</summary>
    internal DateTime? LocalDate(params string[] paths) => ReadValue(paths, value => ExportValueReader.ReadDate(value, isLocalEpoch: true));

    /// <summary>Alandaki dizinin eleman sayısı; dizi yoksa ya da boşsa null.</summary>
    internal decimal? Count(string path)
        => Find(path) is { ValueKind: JsonValueKind.Array } array && array.GetArrayLength() > 0 ? array.GetArrayLength() : null;

    private T? ReadValue<T>(string[] paths, Func<JsonElement, T?> reader) where T : struct
    {
        foreach (var path in paths)
        {
            if (Find(path) is { } element && reader(element) is { } value)
                return value;
        }

        return null;
    }

    private string? ReadJoinedText(string path)
    {
        string? joined = null;
        foreach (var part in path.Split('+'))
        {
            if (Find(part) is { } element && ExportValueReader.ReadText(element) is { } text)
                joined = joined is null ? text : $"{joined} {text}";
        }

        return joined;
    }

    private JsonElement? Find(string path)
    {
        if (path.StartsWith(SubPrefix, StringComparison.Ordinal))
            return Line?.Find(path[SubPrefix.Length..]);

        if (!path.StartsWith(LinePrefix, StringComparison.Ordinal))
            return Record.Find(path);

        var source = Line ?? (HasLineList ? null : Record);
        return source?.Find(path[LinePrefix.Length..]);
    }
}
