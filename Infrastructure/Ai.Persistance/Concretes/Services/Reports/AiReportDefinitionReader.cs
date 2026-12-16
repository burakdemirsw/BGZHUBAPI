using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Ai.Application.DTOs.Report;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Modelin yazdığı rapor isteği: raporun adı, tarifi ve (istendiyse) kaydedileceği kısayol.</summary>
/// <param name="Shortcut">Rapor bu adla kısayol olarak kaydedilir (<see cref="AiReportCommands"/>); istenmediyse null.</param>
internal sealed record AiReportRequest(string Title, AiReportDefinition Definition, string? Shortcut);

/// <summary>Modelin yazdığı rapor isteğini tarife çevirir ve sınırları denetler.</summary>
internal static class AiReportDefinitionReader
{
    private const int DefaultTitleLength = 150;
    private const int MaxSources = 8;
    private const int MaxLinks = 6;
    private const int MaxLinkColumns = 10;
    private const int MaxFilters = 10;
    private const int MaxGroups = 3;
    private const int MaxMeasures = 8;
    private const int MaxColumns = 30;
    private const int MaxLimit = 10_000;
    private const int MaxKeyLength = 40;
    private const int MaxMessageLength = 300;

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    private static readonly StringComparer KeyComparer = StringComparer.OrdinalIgnoreCase;

    /// <summary>Modelin gönderdiği alanlar; hepsi boş gelebilir.</summary>
    private sealed record Request(
        string? Title,
        List<SourceRequest>? Sources,
        string? Period,
        List<LinkRequest>? Links,
        List<AiReportFilter>? Filters,
        List<AiReportGroup>? GroupBy,
        List<AiReportMeasure>? Measures,
        List<string>? Columns,
        string? SortBy,
        bool? SortDescending,
        int? Limit,
        string? Shortcut,
        string? EmptyMessage,
        string? ResultMessage);

    private sealed record SourceRequest(string? ToolName, JsonElement? Arguments, string? Key, ForEachRequest? ForEach);

    private sealed record ForEachRequest(string? Source, string? Column, string? Argument);

    private sealed record LinkRequest(string? Source, string? Column, string? SourceColumn, string? Keep, List<string>? Columns);

    /// <exception cref="ReportDefinitionException">Eksik ya da geçersiz alan; mesaj modele döner.</exception>
    internal static AiReportRequest Read(string argumentsJson)
    {
        Request? request;
        try
        {
            request = JsonSerializer.Deserialize<Request>(argumentsJson, Options);
        }
        catch (JsonException)
        {
            throw new ReportDefinitionException("Rapor isteği okunamadı; alanları araç tanımındaki biçimde gönderin.");
        }

        var title = request?.Title?.Trim();
        if (string.IsNullOrEmpty(title))
            throw new ReportDefinitionException("title zorunludur: raporun kısa Türkçe adı.");

        var sources = ReadSources(request!.Sources);
        var definition = new AiReportDefinition
        {
            Sources = sources,
            Period = ReadPeriod(request.Period),
            Links = ReadLinks(request.Links, sources),
            Filters = Limit(request.Filters, MaxFilters, "filters").ConvertAll(filter => filter with { ValueColumn = NullIfBlank(filter.ValueColumn) }),
            GroupBy = Limit(request.GroupBy, MaxGroups, "groupBy").ConvertAll(group => group with { DateUnit = NullIfBlank(group.DateUnit) }),
            Measures = Limit(request.Measures, MaxMeasures, "measures").ConvertAll(measure => measure with { Title = NullIfBlank(measure.Title), Column = NullIfBlank(measure.Column) }),
            Columns = Limit(request.Columns, MaxColumns, "columns"),
            SortBy = NullIfBlank(request.SortBy),
            SortDescending = request.SortDescending ?? false,
            Limit = request.Limit is > 0 and <= MaxLimit ? request.Limit : null,
            EmptyMessage = ReadMessage(request.EmptyMessage, "emptyMessage"),
            ResultMessage = ReadMessage(request.ResultMessage, "resultMessage")
        };

        Validate(definition);
        return new AiReportRequest(title.Length <= DefaultTitleLength ? title : title[..DefaultTitleLength], definition, ReadShortcut(request.Shortcut));
    }

    private static List<AiReportSource> ReadSources(List<SourceRequest>? sources)
    {
        var read = new List<AiReportSource>();
        foreach (var source in Limit(sources, MaxSources, "sources").Where(source => !string.IsNullOrWhiteSpace(source.ToolName)))
        {
            var key = NullIfBlank(source.Key);
            if (key?.Length > MaxKeyLength)
                throw new ReportDefinitionException($"Kaynağın key alanı en fazla {MaxKeyLength} karakter olur: {key}");
            if (key is not null && read.Exists(previous => KeyComparer.Equals(previous.Key, key)))
                throw new ReportDefinitionException($"Kaynak adı (key) tekrar ediyor: {key}. Her kaynağa ayrı ad verin.");

            read.Add(new AiReportSource(source.ToolName!.Trim(), [ReadArguments(source.Arguments)])
            {
                Key = key,
                ForEach = ReadForEach(source.ForEach, read)
            });
        }

        return read.Count > 0 ? read : throw new ReportDefinitionException("sources zorunludur: en az bir liste aracının adı.");
    }

    /// <summary>Değerler yalnız önceki bir kaynaktan okunur: kaynaklar yazıldığı sırayla çalışır.</summary>
    private static AiReportForEach? ReadForEach(ForEachRequest? forEach, List<AiReportSource> previous)
    {
        if (forEach is null || (string.IsNullOrWhiteSpace(forEach.Source) && string.IsNullOrWhiteSpace(forEach.Column) && string.IsNullOrWhiteSpace(forEach.Argument)))
            return null;

        var source = NullIfBlank(forEach.Source);
        var column = NullIfBlank(forEach.Column);
        var argument = NullIfBlank(forEach.Argument);
        if (source is null || column is null || argument is null)
            throw new ReportDefinitionException("forEach üç alan ister: source (önceki kaynağın key'i), column (değerlerin kolonu), argument (değerin yazılacağı araç argümanı).");

        var referenced = previous.Find(item => KeyComparer.Equals(item.Key, source))
            ?? throw new ReportDefinitionException($"forEach.source önceki bir kaynağın key'i olmalı: \"{source}\" yok. Değerlerin okunacağı kaynağı listede önce yazın.");

        return new AiReportForEach(referenced.Key!, column, argument);
    }

    private static List<AiReportLink> ReadLinks(List<LinkRequest>? links, List<AiReportSource> sources)
    {
        var read = new List<AiReportLink>();
        foreach (var link in Limit(links, MaxLinks, "links"))
        {
            var key = NullIfBlank(link.Source);
            var column = NullIfBlank(link.Column);
            if (key is null || column is null)
                throw new ReportDefinitionException("links öğesi source (eşleşecek kaynağın key'i) ve column (ana tablodaki kolon) ister.");

            var source = sources.Find(item => KeyComparer.Equals(item.Key, key))
                ?? throw new ReportDefinitionException($"links.source bir kaynağın key'i olmalı: \"{key}\" yok. Kaynaklar: {string.Join(", ", sources.Select(item => item.Key).OfType<string>())}");

            var keep = NullIfBlank(link.Keep)?.ToLowerInvariant() ?? AiReportLinkKeeps.Matched;
            if (!AiReportLinkKeeps.Values.Contains(keep))
                throw new ReportDefinitionException($"links.keep tanınmıyor: {keep}. Değerler: {string.Join(", ", AiReportLinkKeeps.Values)}");

            var columns = Limit(link.Columns, MaxLinkColumns, "links.columns").Select(NullIfBlank).OfType<string>().ToList();
            if (keep == AiReportLinkKeeps.Unmatched && columns.Count > 0)
                throw new ReportDefinitionException("keep unmatched olan bağlantı kolon ekleyemez: karşılığı olmayan satırın eklenecek değeri yoktur.");

            read.Add(new AiReportLink(source.Key!, column, NullIfBlank(link.SourceColumn), keep, columns.Count > 0 ? columns : null));
        }

        // Bağlantıda anılan kaynak ana tabloya girmez; tablo boş kalmamalı.
        if (read.Count > 0 && sources.TrueForAll(source => read.Exists(link => KeyComparer.Equals(link.Source, source.Key))))
            throw new ReportDefinitionException("Bütün kaynaklar links'te anılmış: ana tablo olacak en az bir kaynak links'in dışında kalmalı.");

        return read;
    }

    private static string? ReadShortcut(string? shortcut)
        => string.IsNullOrWhiteSpace(shortcut) ? null
            : AiReportCommands.Normalize(shortcut) ?? throw new ReportDefinitionException(AiReportCommands.Rule);

    private static string? ReadMessage(string? message, string name)
    {
        var text = AiReportText.ToSingleLine(message);
        return text.Length == 0 ? null
            : text.Length <= MaxMessageLength ? text
            : throw new ReportDefinitionException($"{name} en fazla {MaxMessageLength} karakter olur.");
    }

    /// <summary>Argümanlar metin olarak istenir; model nesne de gönderebilir.</summary>
    private static string ReadArguments(JsonElement? arguments)
    {
        var json = arguments switch
        {
            { ValueKind: JsonValueKind.String } text => text.GetString(),
            { ValueKind: JsonValueKind.Object } element => element.GetRawText(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(json))
            return "{}";

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
                return json;
        }
        catch (JsonException)
        {
            // Aşağıdaki hata modele döner.
        }

        throw new ReportDefinitionException("Kaynağın arguments alanı JSON nesnesi olmalı, ör. {\"status\":\"Delivered\"}.");
    }

    private static string? ReadPeriod(string? period)
    {
        var code = NullIfBlank(period);
        return code is null || AiReportPeriods.IsValid(code)
            ? code?.ToLowerInvariant()
            : throw new ReportDefinitionException($"period tanınmıyor: {code}. Değerler: {string.Join(", ", AiReportPeriods.Codes)}");
    }

    private static void Validate(AiReportDefinition definition)
    {
        if (definition.Filters.Find(filter => string.IsNullOrWhiteSpace(filter.Column) || !AiReportOperators.All.Contains(filter.Operator)) is { } filter)
            throw new ReportDefinitionException($"Süzgeç geçersiz: {filter.Column} {filter.Operator}. İşlemler: {string.Join(", ", AiReportOperators.All)}");

        if (definition.Filters.Find(item => item.ValueColumn is not null && item.Operator is AiReportOperators.Empty or AiReportOperators.NotEmpty or AiReportOperators.Contains) is { } columnFilter)
            throw new ReportDefinitionException($"valueColumn yalnız eq, neq, gt, gte, lt, lte ile kullanılır: {columnFilter.Column} {columnFilter.Operator}.");

        if (definition.GroupBy.Exists(group => string.IsNullOrWhiteSpace(group.Column) || (group.DateUnit is not null && !AiReportDateUnits.All.Contains(group.DateUnit))))
            throw new ReportDefinitionException($"groupBy kolon adı ve yalnız tarih kolonunda dateUnit ({string.Join(", ", AiReportDateUnits.All)}) alır.");

        if (definition.Measures.Find(measure => !AiReportFunctions.All.Contains(measure.Function)) is { } measure)
            throw new ReportDefinitionException($"Ölçü tanınmıyor: {measure.Function}. Değerler: {string.Join(", ", AiReportFunctions.All)}");
    }

    private static List<T> Limit<T>(List<T>? items, int max, string name)
        => items is null ? []
            : items.Count <= max ? items
            : throw new ReportDefinitionException($"{name} en fazla {max} öğe alır.");

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
