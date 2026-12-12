using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Ai.Application.DTOs.Report;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Modelin yazdığı rapor isteğini tarife çevirir ve sınırları denetler.</summary>
internal static class AiReportDefinitionReader
{
    private const int DefaultTitleLength = 150;
    private const int MaxSources = 6;
    private const int MaxFilters = 10;
    private const int MaxGroups = 3;
    private const int MaxMeasures = 8;
    private const int MaxColumns = 30;
    private const int MaxLimit = 10_000;

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Modelin gönderdiği alanlar; hepsi boş gelebilir.</summary>
    private sealed record Request(
        string? Title,
        List<SourceRequest>? Sources,
        string? Period,
        List<AiReportFilter>? Filters,
        List<AiReportGroup>? GroupBy,
        List<AiReportMeasure>? Measures,
        List<string>? Columns,
        string? SortBy,
        bool? SortDescending,
        int? Limit);

    private sealed record SourceRequest(string? ToolName, JsonElement? Arguments);

    /// <exception cref="ReportDefinitionException">Eksik ya da geçersiz alan; mesaj modele döner.</exception>
    internal static (string Title, AiReportDefinition Definition) Read(string argumentsJson)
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

        var definition = new AiReportDefinition
        {
            Sources = ReadSources(request!.Sources),
            Period = ReadPeriod(request.Period),
            Filters = Limit(request.Filters, MaxFilters, "filters"),
            GroupBy = Limit(request.GroupBy, MaxGroups, "groupBy").ConvertAll(group => group with { DateUnit = NullIfBlank(group.DateUnit) }),
            Measures = Limit(request.Measures, MaxMeasures, "measures").ConvertAll(measure => measure with { Title = NullIfBlank(measure.Title), Column = NullIfBlank(measure.Column) }),
            Columns = Limit(request.Columns, MaxColumns, "columns"),
            SortBy = NullIfBlank(request.SortBy),
            SortDescending = request.SortDescending ?? false,
            Limit = request.Limit is > 0 and <= MaxLimit ? request.Limit : null
        };

        Validate(definition);
        return (title.Length <= DefaultTitleLength ? title : title[..DefaultTitleLength], definition);
    }

    private static List<AiReportSource> ReadSources(List<SourceRequest>? sources)
    {
        var read = Limit(sources, MaxSources, "sources")
            .Where(source => !string.IsNullOrWhiteSpace(source.ToolName))
            .Select(source => new AiReportSource(source.ToolName!.Trim(), [ReadArguments(source.Arguments)]))
            .ToList();

        return read.Count > 0 ? read : throw new ReportDefinitionException("sources zorunludur: en az bir liste aracının adı.");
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
