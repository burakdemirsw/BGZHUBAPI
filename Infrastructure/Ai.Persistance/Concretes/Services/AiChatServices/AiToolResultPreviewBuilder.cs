using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Tool çıktısını modele geri verilecek, boyutu sınırlandırılmış önizleme JSON'una dönüştürür.
/// Büyük sonuç kümelerinin context penceresini doldurmasını engeller.
/// </summary>
internal static class AiToolResultPreviewBuilder
{
    private const int MaxPreviewProperties = 20;
    private const int MaxNestedArrayItems = 5;
    private const int MaxPreviewDepth = 4;

    // Sonuç, sorunun kalan her araç turunda modele yeniden gider: tek geniş liste (100 satır x 20 kolon) bütün soruyu şişirir.
    // Yaklaşık 10 bin token; bugünkü en uzun sonuçların birkaç katı.
    private const int MaxPreviewCharacters = 40_000;

    private static readonly PreviewLimits DefaultLimits = new(MaxRows: 10, MaxStringLength: 300);

    // Özel sorguda model sonucun tamamına bakar: 24 saatin, 31 günün ya da tablo kolonlarının ilk 10'u yanlış sonuca götürür.
    private static readonly PreviewLimits CustomQueryLimits = new(MaxRows: 100, MaxStringLength: 2000);

    private const string ExcelDownloadHint = "Cevabının altında Excel indir düğmesi çıkar; dosyada listenin tamamı bulunur.";

    /// <summary>Önizlemenin satır ve metin sınırı.</summary>
    private sealed record PreviewLimits(int MaxRows, int MaxStringLength);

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

        if (!string.IsNullOrEmpty(execution.ModelResultJson))
            return execution.ModelResultJson;

        if (string.IsNullOrWhiteSpace(execution.ResponseJson))
            return JsonSerializer.Serialize(new ToolResultEnvelope(true, execution.ToolName, execution.RowCount, "none", null, null, false));

        var limits = NebimCustomQueryTools.IsCustomQueryTool(execution.ToolName) ? CustomQueryLimits : DefaultLimits;

        try
        {
            using var document = JsonDocument.Parse(execution.ResponseJson);
            var isTruncated = false;
            // Sayfa bilgisiyle sarılı listenin kayıtları en dıştaki liste gibi sayılır; iç içe liste sınırına (5) düşmez.
            var listPropertyName = AiToolResultCollection.FindListPropertyName(document.RootElement);
            var (preview, previewText) = FitToLength(
                BuildPreviewValue(document.RootElement, depth: 0, limits, ref isTruncated, listPropertyName), listPropertyName, ref isTruncated);
            var previewItemCount = CountPreviewRows(preview, listPropertyName);

            // Yalnız sayı sorulduysa ve toplam biliniyorsa sayfanın adedi verilmez; model onu toplam sanmasın.
            var rowCount = !execution.IsShownOnScreen && execution.TotalCount.HasValue ? null : execution.RowCount;
            int? omittedRowCount = rowCount.HasValue && previewItemCount.HasValue
                ? Math.Max(rowCount.Value - previewItemCount.Value, 0)
                : null;

            return JsonSerializer.Serialize(new ToolResultEnvelope(
                true,
                execution.ToolName,
                rowCount,
                previewText is null ? ResolvePreviewType(document.RootElement.ValueKind) : "text",
                previewItemCount,
                omittedRowCount,
                isTruncated,
                execution.TotalCount,
                execution.IsShownOnScreen ? null : false,
                execution is { IsExportable: true, IsShownOnScreen: true, RowCount: > 0 } ? ExcelDownloadHint : null,
                Preview: preview,
                PreviewText: previewText));
        }
        catch (JsonException)
        {
            var isTextTruncated = execution.ResponseJson.Length > limits.MaxStringLength;
            var fallbackText = isTextTruncated
                ? execution.ResponseJson[..limits.MaxStringLength] + "..."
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

    /// <summary>Önizlemedeki kayıt sayısı: kök listenin ya da sarılı asıl listenin satırları; liste yoksa <c>null</c>.</summary>
    private static int? CountPreviewRows(object? preview, string? listPropertyName)
        => preview switch
        {
            List<object?> rows => rows.Count,
            Dictionary<string, object?> wrapper when listPropertyName is not null
                && wrapper.TryGetValue(listPropertyName, out var value) && value is List<object?> rows => rows.Count,
            _ => null
        };

    /// <summary>
    /// Önizlemeyi uzunluk sınırına indirir: listede (sarılı listede de) sığmayan son satırlar atılır. İlk satırı bile
    /// sığmayan liste ve uzun nesne kesilmiş metin olarak döner.
    /// </summary>
    private static (object? Preview, string? Text) FitToLength(object? preview, string? listPropertyName, ref bool isTruncated)
    {
        var json = JsonSerializer.Serialize(preview);
        if (json.Length <= MaxPreviewCharacters)
            return (preview, null);

        isTruncated = true;

        if (preview is List<object?> rows)
        {
            var fittingRowCount = CountFittingRows(rows, MaxPreviewCharacters);
            if (fittingRowCount > 0)
                return (rows.GetRange(0, fittingRowCount), null);
        }

        if (preview is Dictionary<string, object?> wrapper && listPropertyName is not null
            && wrapper.TryGetValue(listPropertyName, out var value) && value is List<object?> wrappedRows)
        {
            var emptyWrapper = new Dictionary<string, object?>(wrapper, StringComparer.OrdinalIgnoreCase) { [listPropertyName] = new List<object?>() };
            var fittingRowCount = CountFittingRows(wrappedRows, MaxPreviewCharacters - JsonSerializer.Serialize(emptyWrapper).Length);
            if (fittingRowCount > 0)
                return (new Dictionary<string, object?>(wrapper, StringComparer.OrdinalIgnoreCase)
                {
                    [listPropertyName] = wrappedRows.GetRange(0, fittingRowCount)
                }, null);
        }

        return (null, json[..MaxPreviewCharacters] + "...");
    }

    private static int CountFittingRows(List<object?> rows, int maxCharacters)
    {
        var length = 0;
        for (var index = 0; index < rows.Count; index++)
        {
            // Satırlar arasındaki virgül de sayılır
            length += JsonSerializer.Serialize(rows[index]).Length + 1;
            if (length > maxCharacters)
                return index;
        }

        return rows.Count;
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

    /// <param name="listPropertyName">Kök nesnedeki asıl kayıt listesinin adı (<see cref="AiToolResultCollection"/>); yalnız kökte kullanılır.</param>
    private static object? BuildPreviewValue(JsonElement element, int depth, PreviewLimits limits, ref bool isTruncated, string? listPropertyName = null)
    {
        if (depth >= MaxPreviewDepth)
        {
            isTruncated = true;
            return element.ValueKind switch
            {
                JsonValueKind.Array => $"Array({element.GetArrayLength()} items)",
                JsonValueKind.Object => "Object(truncated)",
                _ => ReadScalarPreview(element, limits, ref isTruncated)
            };
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var dictionary = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in element.EnumerateObject())
                {
                    // Kökteki asıl liste kök dizisi gibi okunur (aynı satır sınırı ve derinlik) ve alan sınırına takılmaz.
                    var isRecordList = depth == 0 && listPropertyName is not null && property.NameEquals(listPropertyName);
                    if (dictionary.Count >= MaxPreviewProperties && !isRecordList)
                    {
                        isTruncated = true;
                        continue;
                    }

                    dictionary[property.Name] = BuildPreviewValue(property.Value, isRecordList ? depth : depth + 1, limits, ref isTruncated);
                }

                return dictionary;
            }

            case JsonValueKind.Array:
            {
                var list = new List<object?>();
                var itemLimit = depth == 0 ? limits.MaxRows : MaxNestedArrayItems;
                foreach (var item in element.EnumerateArray())
                {
                    if (list.Count >= itemLimit)
                    {
                        isTruncated = true;
                        break;
                    }

                    list.Add(BuildPreviewValue(item, depth + 1, limits, ref isTruncated));
                }

                return list;
            }

            default:
                return ReadScalarPreview(element, limits, ref isTruncated);
        }
    }

    private static object? ReadScalarPreview(JsonElement element, PreviewLimits limits, ref bool isTruncated)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => TruncateString(element.GetString(), limits.MaxStringLength, ref isTruncated),
            JsonValueKind.Number when element.TryGetInt64(out var intValue) => intValue,
            JsonValueKind.Number when element.TryGetDecimal(out var decimalValue) => decimalValue,
            JsonValueKind.Number when element.TryGetDouble(out var doubleValue) => doubleValue,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };
    }

    private static string? TruncateString(string? value, int maxLength, ref bool isTruncated)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value;

        isTruncated = true;
        return value[..maxLength] + "...";
    }
}
