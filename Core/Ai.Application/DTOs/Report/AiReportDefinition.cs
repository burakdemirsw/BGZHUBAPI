using System.Collections.Generic;

namespace Ai.Application.DTOs.Report;

/// <summary>
/// Özel raporun tarifi: hangi listeler okunur, satırlar nasıl süzülür, gruplanır, toplanır. Hesabı AI değil sunucu yapar;
/// AI yalnız bu tarifi yazar. Kolonlar Excel'deki başlıklarıyla anılır (ör. "Sipariş No").
/// </summary>
public sealed record AiReportDefinition
{
    /// <summary>
    /// Birden çok kaynak tek tabloda birleşir; "Kaynak" kolonu hangi listeden geldiğini yazar. <see cref="Links"/>'te anılan
    /// kaynak birleşmez, ana tabloyu süzer ya da ona kolon ekler.
    /// </summary>
    public List<AiReportSource> Sources { get; init; } = [];

    /// <summary>Ana tablonun satırlarını başka kaynaktaki kayıtlarla eşleştirir; sırayla uygulanır, süzgeçlerden önce.</summary>
    public List<AiReportLink> Links { get; init; } = [];

    /// <summary>Kısayolla çalışınca sonuç boşsa yazılacak cümle (ör. "Ticimax'e akmayan sipariş yok."); boşsa genel cümle.</summary>
    public string? EmptyMessage { get; init; }

    /// <summary>Kısayolla çalışınca sonuç doluysa yazılacak cümle; <c>{adet}</c> satır sayısıyla değişir.</summary>
    public string? ResultMessage { get; init; }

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
public sealed record AiReportSource(string ToolName, List<string> Arguments)
{
    /// <summary>Kaynağın kısa adı (ör. Ticimax); <see cref="AiReportLink"/> ve <see cref="AiReportForEach"/> bu adla anar.</summary>
    public string? Key { get; init; }

    /// <summary>Araç, önceki bir kaynağın her değeri için ayrı çağrılır; boşsa bir kez.</summary>
    public AiReportForEach? ForEach { get; init; }
}

/// <summary>
/// Aracı önceki bir kaynağın kolonundaki her değerle çağırır (ör. her Trendyol siparişinin numarasıyla Ticimax'te sipariş
/// arar). Sonucun satırlarına aranan değer <see cref="AiReportForEach.ValueHeader"/> kolonuyla yazılır.
/// </summary>
/// <param name="Source">Değerlerin okunduğu kaynağın <see cref="AiReportSource.Key"/>'i; bu kaynaktan önce yazılmıştır.</param>
/// <param name="Column">Değerlerin kolonu (başlığıyla).</param>
/// <param name="Argument">Değerin yazılacağı araç argümanı.</param>
public sealed record AiReportForEach(string Source, string Column, string Argument)
{
    public const string ValueHeader = "Aranan Değer";
}

/// <summary>Ana tablonun satırlarını bir kaynağın kayıtlarıyla eşleştirir (değerler büyük / küçük harfe bakılmadan aynıysa).</summary>
/// <param name="Source">Eşleştirilen kaynağın <see cref="AiReportSource.Key"/>'i.</param>
/// <param name="Column">Ana tablodaki kolon.</param>
/// <param name="SourceColumn">Kaynaktaki kolon; boşsa <paramref name="Column"/> ile aynı ad.</param>
/// <param name="Keep"><see cref="AiReportLinkKeeps"/> değeri.</param>
/// <param name="Columns">Eşleşen kayıttan ana tabloya eklenecek kolonlar; tabloda "{Kaynak adı} {Kolon}" başlığını alır.</param>
public sealed record AiReportLink(string Source, string Column, string? SourceColumn, string Keep, List<string>? Columns = null);

public static class AiReportLinkKeeps
{
    /// <summary>Yalnız kaynakta karşılığı olan satırlar kalır.</summary>
    public const string Matched = "matched";

    /// <summary>Yalnız kaynakta karşılığı olmayan satırlar kalır (ör. Ticimax'e akmayan siparişler).</summary>
    public const string Unmatched = "unmatched";

    /// <summary>Bütün satırlar kalır; karşılığı olanlara kolonlar eklenir.</summary>
    public const string All = "all";

    public static readonly IReadOnlyList<string> Values = [Matched, Unmatched, All];
}

/// <param name="Operator"><see cref="AiReportOperators"/> değeri.</param>
/// <param name="ValueColumn">Doluysa satır, sabit değerle değil aynı satırın bu kolonuyla karşılaştırılır.</param>
public sealed record AiReportFilter(string Column, string Operator, string? Value = null, string? ValueColumn = null);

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
