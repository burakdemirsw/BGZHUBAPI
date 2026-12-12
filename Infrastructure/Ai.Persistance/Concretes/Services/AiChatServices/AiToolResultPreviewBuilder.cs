using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Tool çıktısını modele geri verilecek, boyutu sınırlandırılmış önizleme JSON'una dönüştürür.
/// Büyük sonuç kümelerinin context penceresini doldurmasını engeller.
/// </summary>
internal static class AiToolResultPreviewBuilder
{
    private const int MaxPreviewRows = 10;
    private const int MaxPreviewProperties = 20;
    private const int MaxNestedArrayItems = 5;
    private const int MaxPreviewDepth = 4;
    private const int MaxPreviewStringLength = 300;

    private const string ExcelDownloadHint = "Cevabının altında Excel indir düğmesi çıkar; dosyada listenin tamamı bulunur.";

    /// <summary>
    /// Modele gönderilen tool sonucu zarfı. Alan adları model yönergeleriyle (rowCount, previewRowCount...) eşleşir.
    /// </summary>
    private sealed record ToolResultEnvelope(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("toolName")] string ToolName,
        [property: JsonPropertyName("rowCount")] int? RowCount,
        [property: JsonPropertyName("previewType")] string PreviewType,
        [property: JsonPropertyName("previewRowCount")] int? PreviewRowCount,
        [property: JsonPropertyName("omittedRowCount")] int? OmittedRowCount,
        [property: JsonPropertyName("isPreviewTruncated")] bool IsPreviewTruncated,
        [property: JsonPropertyName("totalCount"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TotalCount = null,
        [property: JsonPropertyName("isShownOnScreen"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? IsShownOnScreen = null,
        [property: JsonPropertyName("excelDownload"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ExcelDownload = null,
        [property: JsonPropertyName("preview"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Preview = null,
        [property: JsonPropertyName("previewText"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PreviewText = null);

    internal static string Build(NebimToolExecutionResponse execution)
    {
        if (!execution.Success)
            return JsonSerializer.Serialize(new { success = false, toolName = execution.ToolName, error = execution.Error ?? "Tool execution failed." });

        if (string.IsNullOrWhiteSpace(execution.ResponseJson))
            return JsonSerializer.Serialize(new ToolResultEnvelope(true, execution.ToolName, execution.RowCount, "none", null, null, false));

        try
        {
            using var document = JsonDocument.Parse(execution.ResponseJson);
            var isTruncated = false;
            var preview = BuildPreviewValue(document.RootElement, depth: 0, ref isTruncated);
            var previewItemCount = preview is List<object?> list ? list.Count : (int?)null;

            // Yalnız sayı sorulduysa ve toplam biliniyorsa sayfanın adedi verilmez; model onu toplam sanmasın.
            var rowCount = !execution.IsShownOnScreen && execution.TotalCount.HasValue ? null : execution.RowCount;
            int? omittedRowCount = rowCount.HasValue && previewItemCount.HasValue
                ? Math.Max(rowCount.Value - previewItemCount.Value, 0)
                : null;

            return JsonSerializer.Serialize(new ToolResultEnvelope(
                true,
                execution.ToolName,
                rowCount,
                ResolvePreviewType(document.RootElement.ValueKind),
                previewItemCount,
                omittedRowCount,
                isTruncated,
                execution.TotalCount,
                execution.IsShownOnScreen ? null : false,
                execution is { IsExportable: true, IsShownOnScreen: true, RowCount: > 0 } ? ExcelDownloadHint : null,
                Preview: preview));
        }
        catch (JsonException)
        {
            var isTextTruncated = execution.ResponseJson.Length > MaxPreviewStringLength;
            var fallbackText = isTextTruncated
                ? execution.ResponseJson[..MaxPreviewStringLength] + "..."
                : execution.ResponseJson;

            return JsonSerializer.Serialize(new ToolResultEnvelope(
                true,
                execution.ToolName,
                execution.RowCount,
                "text",
                null,
                null,
                isTextTruncated,
                PreviewText: fallbackText));
        }
    }

    private static string ResolvePreviewType(JsonValueKind valueKind)
    {
        return valueKind switch
        {
            JsonValueKind.Array => "array",
            JsonValueKind.Object => "object",
            JsonValueKind.String => "string",
            JsonValueKind.Number => "number",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            JsonValueKind.Null => "null",
            _ => "unknown"
        };
    }

    private static object? BuildPreviewValue(JsonElement element, int depth, ref bool isTruncated)
    {
        if (depth >= MaxPreviewDepth)
        {
            isTruncated = true;
            return element.ValueKind switch
            {
                JsonValueKind.Array => $"Array({element.GetArrayLength()} items)",
                JsonValueKind.Object => "Object(truncated)",
                _ => ReadScalarPreview(element, ref isTruncated)
            };
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var dictionary = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in element.EnumerateObject())
                {
                    if (dictionary.Count >= MaxPreviewProperties)
                    {
                        isTruncated = true;
                        break;
                    }

                    dictionary[property.Name] = BuildPreviewValue(property.Value, depth + 1, ref isTruncated);
                }

                return dictionary;
            }

            case JsonValueKind.Array:
            {
                var list = new List<object?>();
                var itemLimit = depth == 0 ? MaxPreviewRows : MaxNestedArrayItems;
                foreach (var item in element.EnumerateArray())
                {
                    if (list.Count >= itemLimit)
                    {
                        isTruncated = true;
                        break;
                    }

                    list.Add(BuildPreviewValue(item, depth + 1, ref isTruncated));
                }

                return list;
            }

            default:
                return ReadScalarPreview(element, ref isTruncated);
        }
    }

    private static object? ReadScalarPreview(JsonElement element, ref bool isTruncated)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => TruncateString(element.GetString(), ref isTruncated),
            JsonValueKind.Number when element.TryGetInt64(out var intValue) => intValue,
            JsonValueKind.Number when element.TryGetDecimal(out var decimalValue) => decimalValue,
            JsonValueKind.Number when element.TryGetDouble(out var doubleValue) => doubleValue,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };
    }

    private static string? TruncateString(string? value, ref bool isTruncated)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= MaxPreviewStringLength)
            return value;

        isTruncated = true;
        return value[..MaxPreviewStringLength] + "...";
    }
}
