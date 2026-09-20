using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;
using ClosedXML.Excel;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Tool çıktılarını Excel dosyasına yazar ve indirme URL'i üretir.
/// Şu an akışta çağrılmıyor (Excel export devre dışı); yeniden etkinleştirildiğinde
/// AiChatService bu sınıfı kullanmalıdır. Dosya I/O yaptığı için sohbet hattında
/// eşzamanlılık limiti altında çalıştırılmalıdır.
/// </summary>
internal static class AiChatExcelExportBuilder
{
    private const int MaxTableRows = 100;
    private const int MaxSheetNameLength = 31;

    /// <summary>
    /// Sayfa üretilebilirse dosyayı yazar ve göreli indirme yolunu döner; tablo yoksa null.
    /// </summary>
    internal static async Task<string?> TryCreateAsync(List<NebimToolExecutionResponse> toolExecutions, string webRootPath, Guid companyId, Guid conversationId)
    {
        var sheets = BuildSheets(toolExecutions);
        if (sheets.Count == 0)
            return null;

        var exportDirectory = Path.Combine(webRootPath, "public", "exports", companyId.ToString("N"), conversationId.ToString("N"));
        Directory.CreateDirectory(exportDirectory);

        var fileName = $"nebim-export-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}.xlsx";
        var filePath = Path.Combine(exportDirectory, fileName);

        using var workbook = new XLWorkbook();

        foreach (var sheet in sheets)
        {
            var worksheet = workbook.Worksheets.Add(sheet.Name);

            for (var columnIndex = 0; columnIndex < sheet.Columns.Count; columnIndex++)
            {
                var cell = worksheet.Cell(1, columnIndex + 1);
                cell.Value = sheet.Columns[columnIndex];
                cell.Style.Font.Bold = true;
            }

            for (var rowIndex = 0; rowIndex < sheet.Rows.Count; rowIndex++)
            {
                var row = sheet.Rows[rowIndex];
                for (var columnIndex = 0; columnIndex < sheet.Columns.Count; columnIndex++)
                {
                    row.TryGetValue(sheet.Columns[columnIndex], out var cellValue);
                    worksheet.Cell(rowIndex + 2, columnIndex + 1).Value = cellValue ?? string.Empty;
                }
            }

            worksheet.Columns().AdjustToContents();
        }

        await Task.Run(() => workbook.SaveAs(filePath));

        return $"/public/exports/{companyId:N}/{conversationId:N}/{Uri.EscapeDataString(fileName)}";
    }

    private static List<ExcelSheetData> BuildSheets(List<NebimToolExecutionResponse> toolExecutions)
    {
        var sheets = new List<ExcelSheetData>();
        var usedSheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var execution in toolExecutions.Where(execution => execution.Success && !string.IsNullOrWhiteSpace(execution.ResponseJson)))
        {
            try
            {
                using var document = JsonDocument.Parse(execution.ResponseJson);
                var table = AiChatRenderPayloadBuilder.TryBuildTableData(document.RootElement, execution.RowCount, MaxTableRows);
                if (table is null || table.Columns.Count == 0 || table.Rows.Count == 0)
                    continue;

                sheets.Add(new ExcelSheetData(BuildUniqueWorksheetName(execution.ToolName, usedSheetNames), table.Columns, table.Rows));
            }
            catch (JsonException)
            {
                // Geçersiz JSON çıktısı için sayfa üretilmez.
            }
        }

        return sheets;
    }

    /// <summary>
    /// Aynı tool birden fazla kez çalıştığında Excel sayfa adlarının çakışmasını engeller.
    /// </summary>
    private static string BuildUniqueWorksheetName(string? toolName, HashSet<string> usedSheetNames)
    {
        var baseName = SanitizeWorksheetName(toolName);
        if (usedSheetNames.Add(baseName))
            return baseName;

        for (var suffix = 2; ; suffix++)
        {
            var suffixText = $"_{suffix}";
            var trimmedBase = baseName.Length + suffixText.Length <= MaxSheetNameLength
                ? baseName
                : baseName[..(MaxSheetNameLength - suffixText.Length)];

            var candidate = trimmedBase + suffixText;
            if (usedSheetNames.Add(candidate))
                return candidate;
        }
    }

    private static string SanitizeWorksheetName(string? value)
    {
        var raw = string.IsNullOrWhiteSpace(value) ? "Sheet1" : value.Trim();
        var invalidChars = Path.GetInvalidFileNameChars().Concat(['[', ']', '*', '?', '/', '\\']).ToHashSet();
        var cleaned = new string(raw.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray());
        return cleaned.Length <= MaxSheetNameLength ? cleaned : cleaned[..MaxSheetNameLength];
    }

    private sealed record ExcelSheetData(string Name, List<string> Columns, List<Dictionary<string, string?>> Rows);
}
