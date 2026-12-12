using System.Linq;
using System.Net;
using System.Text;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <param name="Link">Raporun paneldeki adresi; alıcı raporu göremiyorsa null.</param>
internal sealed record AiReportMailContent(string ReportName, AiReportRun Run, string SenderName, string? Note, bool IsScheduled, bool HasAttachment, string? Link);

/// <summary>
/// Rapor mailinin gövdesi. Mail programları sayfa stilini okumadığı için biçim satır içidir. Rapordaki ve nottaki bütün
/// metin kaçışlıdır.
/// </summary>
internal static class AiReportMailComposer
{
    private const int MaxMailRows = 20;
    private const string CellStyle = "border:1px solid #dfe3e8;padding:6px 10px;white-space:nowrap;";
    private const string TotalStyle = "font-weight:600;background:#f3f5f7;";

    internal static string Compose(AiReportMailContent content)
    {
        var run = content.Run;
        var html = new StringBuilder();
        html.Append("<div style=\"font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#2b2f33;\">");
        html.Append($"<h2 style=\"font-size:18px;margin:0 0 4px;\">{Encode(content.ReportName)}</h2>");
        html.Append($"<p style=\"margin:0 0 12px;color:#6b7280;\">{Encode(Describe(run))}</p>");

        if (!string.IsNullOrWhiteSpace(content.Note))
            html.Append($"<p style=\"margin:0 0 12px;white-space:pre-line;\">{Encode(content.Note)}</p>");

        if (run.IsTruncated)
            html.Append("<p style=\"margin:0 0 12px;color:#b42318;\">Liste çok uzun olduğu için tamamı okunamadı; toplamlar eksiktir. Daha kısa bir dönem seçin.</p>");

        if (run.Table.Sheet.Rows.Count == 0)
            html.Append("<p style=\"margin:0 0 12px;\">Bu dönemde kayıt yok.</p>");
        else
            AppendTable(html, run.Table, content.HasAttachment);

        if (content.Link is not null)
            html.Append($"<p style=\"margin:12px 0;\"><a href=\"{Encode(content.Link)}\" style=\"color:#0b6bcb;\">Raporu BGZHUB'da aç</a></p>");

        html.Append($"<p style=\"margin:16px 0 0;color:#6b7280;font-size:12px;\">{Encode(DescribeSender(content))}</p></div>");
        return html.ToString();
    }

    private static string Describe(AiReportRun run)
    {
        var preparedAt = $"{run.PreparedAt:dd.MM.yyyy HH:mm} itibarıyla";
        return run.PeriodText is { } period ? $"{period} · {preparedAt}" : preparedAt;
    }

    private static string DescribeSender(AiReportMailContent content)
        => content.IsScheduled
            ? $"Bu mail, {content.SenderName} tarafından kurulan zamanlamayla BGZHUB'dan otomatik gönderildi. Almak istemiyorsanız bu maile yanıt vererek bildirin."
            : $"Bu mail {content.SenderName} tarafından BGZHUB'dan gönderildi.";

    private static void AppendTable(StringBuilder html, ReportTable table, bool hasAttachment)
    {
        var sheet = table.Sheet;
        html.Append("<div style=\"overflow-x:auto;\"><table style=\"border-collapse:collapse;font-size:13px;\"><tr>");
        foreach (var column in sheet.Columns)
            html.Append($"<th style=\"{CellStyle}background:#f3f5f7;text-align:{Align(column)};\">{Encode(column.Header)}</th>");
        html.Append("</tr>");

        foreach (var row in sheet.Rows.Take(MaxMailRows))
            AppendRow(html, sheet, row, string.Empty);
        if (table.Totals is { } totals)
            AppendRow(html, sheet, totals, TotalStyle);
        html.Append("</table></div>");

        if (sheet.Rows.Count > MaxMailRows)
        {
            var rest = hasAttachment ? " Tamamı ekteki Excel dosyasındadır." : string.Empty;
            html.Append($"<p style=\"margin:8px 0 0;color:#6b7280;\">İlk {MaxMailRows} satır gösteriliyor (toplam {sheet.Rows.Count}).{rest}</p>");
        }
    }

    private static void AppendRow(StringBuilder html, ExportSheet sheet, object?[] row, string style)
    {
        html.Append("<tr>");
        var cells = ReportCellFormatter.FormatRow(sheet, row);
        for (var index = 0; index < cells.Count; index++)
            html.Append($"<td style=\"{CellStyle}{style}text-align:{Align(sheet.Columns[index])};\">{Encode(cells[index])}</td>");
        html.Append("</tr>");
    }

    private static string Align(ExportSheetColumn column) => ReportCellFormatter.IsNumeric(column) ? "right" : "left";

    private static string Encode(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);
}
