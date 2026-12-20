namespace Extension.Application.DTOs.Nebim;

public record NebimToolExecutionResponse(
    bool Success,
    string ToolName,
    string QueryKey,
    string RouteType,
    string ResponseJson,
    int? RowCount,
    int? DurationMs,
    string? Error)
{
    /// <summary>Sağlayıcının bildirdiği toplam kayıt sayısı (<see cref="RowCount"/> dönen sayfanın adedidir); bilinmiyorsa null.</summary>
    public int? TotalCount { get; init; }

    /// <summary>Kayıtlar sohbet ekranında gösterilsin mi; kullanıcı yalnız sayı / özet sorduysa false.</summary>
    public bool IsShownOnScreen { get; init; } = true;

    /// <summary>Sonucun sohbette görünen adı (müşterinin diliyle); boşsa sonuç başlıksız gösterilir, araç adı gösterilmez.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Aracın çalıştırıldığı argümanlar (JSON).</summary>
    public string? ArgumentsJson { get; init; }

    /// <summary>Sonuç, bütün kayıtlarıyla Excel'e aktarılabilen bir listedir.</summary>
    public bool IsExportable { get; init; }

    /// <summary>Aracın modele verilmek üzere kendi hazırladığı sonuç (özel rapor); boşsa <see cref="ResponseJson"/> özetlenir.</summary>
    public string? ModelResultJson { get; init; }

    /// <summary>
    /// Modele <see cref="ResponseJson"/> yerine önizlenecek kısa kayıtlar; önizleme iç listeleri kesmez. Boşsa ResponseJson önizlenir.
    /// </summary>
    public string? ModelDataJson { get; init; }
}
