using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.DTOs.Report;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Tarifi müşterinin okuyacağı satırlara çevirir; rapora bakan kişi neyin süzülüp toplandığını görür.</summary>
internal static class AiReportDescriber
{
    private static readonly IReadOnlyDictionary<string, string> OperatorLabels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [AiReportOperators.Equal] = "=",
        [AiReportOperators.NotEqual] = "≠",
        [AiReportOperators.Contains] = "içerir:",
        [AiReportOperators.Greater] = ">",
        [AiReportOperators.GreaterOrEqual] = "≥",
        [AiReportOperators.Less] = "<",
        [AiReportOperators.LessOrEqual] = "≤",
        [AiReportOperators.Empty] = "boş",
        [AiReportOperators.NotEmpty] = "dolu"
    };

    private static readonly IReadOnlyDictionary<string, string> DateUnitLabels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [AiReportDateUnits.Day] = "gün",
        [AiReportDateUnits.Week] = "hafta",
        [AiReportDateUnits.Month] = "ay"
    };

    private static readonly IReadOnlyDictionary<string, string> LinkLabels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [AiReportLinkKeeps.Matched] = "karşılığı olanlar",
        [AiReportLinkKeeps.Unmatched] = "karşılığı olmayanlar",
        [AiReportLinkKeeps.All] = "hepsi"
    };

    internal static List<AiReportDetailResponse> Describe(AiReportDefinition definition, IReadOnlyList<string> sourceTitles)
    {
        var details = new List<AiReportDetailResponse> { new("Kaynak", string.Join(", ", sourceTitles)) };
        Add("Her değer için", definition.Sources.Where(source => source.ForEach is not null)
            .Select(source => $"{source.Key ?? source.ToolName}: {source.ForEach!.Source} kaynağındaki her {source.ForEach.Column} aranır"));
        Add("Eşleştirme", definition.Links.Select(link =>
            $"{link.Column} ↔ {link.Source} {link.SourceColumn ?? link.Column} ({LinkLabels.GetValueOrDefault(link.Keep, link.Keep)})"));
        Add("Süzgeç", definition.Filters.Select(filter => $"{filter.Column} {OperatorLabels[filter.Operator]} {filter.ValueColumn ?? filter.Value}".TrimEnd()));
        Add("Gruplama", definition.GroupBy.Select(group => group.DateUnit is { } unit ? $"{group.Column} ({DateUnitLabels[unit]})" : group.Column));
        if (definition.Limit is { } limit)
            details.Add(new("Satır sınırı", $"İlk {limit}"));

        return details;

        void Add(string label, IEnumerable<string> values)
        {
            var text = string.Join(", ", values);
            if (text.Length > 0)
                details.Add(new(label, text));
        }
    }
}
