using System.Collections.Generic;

namespace Ai.Application.DTOs.Report;

/// <summary>
/// Özel raporun tarifi: hangi listeler okunur, satırlar nasıl süzülür, gruplanır, toplanır. Hesabı AI değil sunucu yapar;
/// AI yalnız bu tarifi yazar. Kolonlar Excel'deki başlıklarıyla anılır (ör. "Sipariş No").
/// </summary>
public sealed record AiReportDefinition
{
    /// <summary>Birden çok kaynak tek tabloda birleşir; "Kaynak" kolonu hangi listeden geldiğini yazar.</summary>
    public List<AiReportSource> Sources { get; init; } = [];

    /// <summary>Göreli dönem (<see cref="AiReportPeriods"/>); boşsa kaynaklar kendi argümanlarındaki sabit tarihle okunur.</summary>
    public string? Period { get; init; }

    public List<AiReportFilter> Filters { get; init; } = [];
    public List<AiReportGroup> GroupBy { get; init; } = [];
    public List<AiReportMeasure> Measures { get; init; } = [];

    /// <summary>Gruplanmayan raporda gösterilecek kolonlar; boşsa hepsi.</summary>
    public List<string> Columns { get; init; } = [];

    /// <summary>Sonuç kolonunun başlığı.</summary>
    public string? SortBy { get; init; }

    public bool SortDescending { get; init; }

    /// <summary>En fazla satır; boşsa hepsi.</summary>
    public int? Limit { get; init; }
}

/// <param name="ToolName">Listeyi okuyan AI Sohbet aracı.</param>
/// <param name="Arguments">Aracın argümanları (JSON); dönem seçiliyse yalnız ilki, tarihleri döneme göre yazılarak kullanılır.</param>
public sealed record AiReportSource(string ToolName, List<string> Arguments);

/// <param name="Operator"><see cref="AiReportOperators"/> değeri.</param>
public sealed record AiReportFilter(string Column, string Operator, string? Value = null);

/// <param name="DateUnit">Tarih kolonu için <c>day</c>, <c>week</c> ya da <c>month</c>; boşsa gün.</param>
public sealed record AiReportGroup(string Column, string? DateUnit = null);

/// <param name="Function"><see cref="AiReportFunctions"/> değeri.</param>
/// <param name="Column">Kayıt sayımında (<c>count</c>) boştur.</param>
public sealed record AiReportMeasure(string Function, string? Column = null, string? Title = null);

public static class AiReportOperators
{
    public const string Equal = "eq";
    public const string NotEqual = "neq";
    public const string Contains = "contains";
    public const string Greater = "gt";
    public const string GreaterOrEqual = "gte";
    public const string Less = "lt";
    public const string LessOrEqual = "lte";
    public const string Empty = "empty";
    public const string NotEmpty = "not_empty";

    public static readonly IReadOnlyList<string> All = [Equal, NotEqual, Contains, Greater, GreaterOrEqual, Less, LessOrEqual, Empty, NotEmpty];
}

public static class AiReportFunctions
{
    public const string Count = "count";
    public const string CountDistinct = "count_distinct";
    public const string Sum = "sum";
    public const string Average = "avg";
    public const string Min = "min";
    public const string Max = "max";

    public static readonly IReadOnlyList<string> All = [Count, CountDistinct, Sum, Average, Min, Max];
}

public static class AiReportDateUnits
{
    public const string Day = "day";
    public const string Week = "week";
    public const string Month = "month";

    public static readonly IReadOnlyList<string> All = [Day, Week, Month];
}
