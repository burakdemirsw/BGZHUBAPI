using System;
using System.Globalization;
using System.Text;
using Ai.Application.DTOs.Chat;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>Tablodan indirilecek Excel dosyasını kurar.</summary>
internal static class ExportFileBuilder
{
    private const string DefaultFileName = "rapor";
    private const int MaxFileNameLength = 80;

    /// <param name="preparedAt">Türkiye saatiyle hazırlanma zamanı.</param>
    internal static AiChatExportFile Build(ExportSheet sheet, string title, DateTime preparedAt, bool isTruncated, string? period = null, object?[]? totals = null)
        => new(
            $"{ToFileName(title)}-{preparedAt.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)}.xlsx",
            ExportWorkbookWriter.ContentType,
            ExportWorkbookWriter.Write(sheet, title, preparedAt, isTruncated, period, totals),
            sheet.RecordCount,
            sheet.Rows.Count,
            isTruncated);

    /// <summary>"Trendyol Siparişleri" → "trendyol-siparisleri".</summary>
    internal static string ToFileName(string title)
    {
        var name = new StringBuilder(title.Length);
        foreach (var character in title.Replace('ı', 'i').Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(character))
                name.Append(char.ToLowerInvariant(character));
            else if (character is ' ' or '-' && name.Length > 0 && name[^1] != '-')
                name.Append('-');
        }

        var fileName = name.ToString().TrimEnd('-');
        if (fileName.Length == 0)
            return DefaultFileName;

        return fileName.Length <= MaxFileNameLength ? fileName : fileName[..MaxFileNameLength];
    }
}
