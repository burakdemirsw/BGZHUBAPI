using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Rapor araçlarının sonucu: ekrana çizilecek tablo ve modele dönen özet. Yeni yazılan ve kayıtlı raporda aynıdır.</summary>
internal static class AiReportChatResponse
{
    internal const string RouteType = "report";

    private const int MaxScreenRows = 10;
    private const int MaxStatuses = 20;
    private const string NewReportButtons = "Cevabının altında Raporu kaydet ve Excel indir düğmeleri çıkar; dosyada raporun tamamı bulunur.";
    private const string SavedReportButtons = "Cevabının altında Raporu aç ve Excel indir düğmeleri çıkar; dosyada raporun tamamı bulunur.";
    private const string ScreenHint = "Tablo ekranda gösterilir. Satırları metinde yeniden yazma; "
        + "dönemi, toplamları ve iptallerin dahil olup olmadığını bir iki cümleyle söyle. Kullanıcı raporun birine gönderilmesini isterse " + AiReportMailChatTool.ToolName + " aracını kullan.";

    // Boş rapor da çizilir: "geciken siparişler" gibi bir rapor bugün boşken kaydedilebilsin ve zamanlanabilsin.
    private const string EmptyHint = "Süzgece ve döneme uyan kayıt yok; ekranda boş rapor görünür. Kullanıcıya kayıt olmadığını söyle. Rapor bu hâliyle de "
        + "kaydedilebilir, gönderilebilir ve zamanlanabilir (" + AiReportMailChatTool.ToolName + "); kullanıcı sonuç bekliyorsa farklı dönem ya da süzgeç öner.";

    private static readonly JsonSerializerOptions ModelJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>Ekrana çizilen rapor. <paramref name="note"/>: modelin kullanıcıya söylemesi gereken ek bilgi.</summary>
    internal static NebimToolExecutionResponse Success(string toolName, AiChatReport report, AiReportRun run, string? note = null)
    {
        var sheet = run.Table.Sheet;
        var columns = sheet.Columns.Select(column => column.Header).ToList();
        var rows = sheet.Rows.Take(MaxScreenRows).Select(row => ToDictionary(columns, ReportCellFormatter.FormatRow(sheet, row))).ToList();
        var totals = run.Table.Totals is { } values ? ToDictionary(columns, ReportCellFormatter.FormatRow(sheet, values)) : null;

        var table = new AiChatTableData(columns, rows, sheet.Rows.Count, sheet.Rows.Count > rows.Count, totals,
            AiChatChartBuilder.Build(sheet, report.Definition, run.IsTruncated));
        var modelResult = JsonSerializer.Serialize(new
        {
            success = true,
            title = report.Title,
            period = run.PeriodText,
            rowCount = sheet.Rows.Count,
            sourceRecordCount = sheet.RecordCount,
            totals,
            preview = rows,
            sourceRowsByStatus = run.StatusCounts.Count > 0 ? run.StatusCounts.OrderByDescending(status => status.Value).Take(MaxStatuses).ToDictionary() : null,
            warning = run.IsTruncated ? "Liste çok uzun: okunabilen kısım hesaplandı, sonuç eksiktir. Kullanıcıya söyle ve daha kısa dönem öner." : null,
            note,
            excelDownload = rows.Count == 0 ? null : report.SavedReportId is null ? NewReportButtons : SavedReportButtons,
            hint = rows.Count == 0 ? EmptyHint : ScreenHint
        }, ModelJsonOptions);

        return new NebimToolExecutionResponse(true, toolName, toolName, RouteType, JsonSerializer.Serialize(table), rows.Count, null, null)
        {
            TotalCount = sheet.Rows.Count,
            ArgumentsJson = JsonSerializer.Serialize(report),
            ModelResultJson = modelResult
        };
    }

    /// <summary>Çizilecek tablosu olmayan sonuç; yalnız modele döner.</summary>
    internal static NebimToolExecutionResponse HiddenResult(string toolName, object result)
        => new(true, toolName, toolName, RouteType, "[]", 0, null, null)
        {
            IsShownOnScreen = false,
            ModelResultJson = JsonSerializer.Serialize(result, ModelJsonOptions)
        };

    internal static NebimToolExecutionResponse Failure(string toolName, string message)
        => new(false, toolName, toolName, RouteType, string.Empty, null, null, message);

    private static Dictionary<string, string?> ToDictionary(List<string> columns, List<string?> cells)
        => columns.Zip(cells).ToDictionary(pair => pair.First, pair => pair.Second);
}
