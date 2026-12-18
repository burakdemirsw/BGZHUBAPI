using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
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

    // Aracın kısalttığı kayıtların iç listesi (ürünün bedenleri, siparişin satırları, özetin en çok satanları) asıl bilgidir;
    // yalnız uzunluk sınırı (MaxPreviewCharacters) keser.
    private const int MaxModelDataNestedItems = 100;

    // Sonuç, sorunun kalan her araç turunda modele yeniden gider: tek geniş liste (100 satır x 20 kolon) bütün soruyu şişirir.
    // Yaklaşık 10 bin token; bugünkü en uzun sonuçların birkaç katı.
    private const int MaxPreviewCharacters = 40_000;

    private static readonly PreviewLimits DefaultLimits = new(MaxRows: 10, MaxStringLength: 300);

    // Aracın modele kısalttığı kayıtlar (ModelDataJson): satır sınırı aynı, iç listeler kesilmez. Alanları araç seçtiği için alan
    // sınırı da yoktur: 20'yi aşan ikas siparişinin faturası, satırları ve özetin fatura dağılımı modele gitmiyordu (2026-12-19).
    private static readonly PreviewLimits ModelDataLimits = new(
        MaxRows: 10, MaxStringLength: 300, MaxNestedItems: MaxModelDataNestedItems, MaxProperties: int.MaxValue);

    // Özel sorguda model sonucun tamamına bakar: 24 saatin, 31 günün ya da tablo kolonlarının ilk 10'u yanlış sonuca götürür.
    private static readonly PreviewLimits CustomQueryLimits = new(MaxRows: 100, MaxStringLength: 2000);

    // Tek sayfaya sığmayan özel sorgu listesinin tamamını model zaten göremez; liste ekranda ve Excel'dedir, model özet yazar.
    // 100 satır sorunun kalan her isteğinde yeniden okunuyordu (384 satırlık iptal listesinde ~11 bin token, cevap iki cümle).
    private static readonly PreviewLimits PartialListLimits = new(MaxRows: 30, MaxStringLength: 300);

    // "Toplam ya da dağılım gerekiyorsa ayrı sorgu yaz" denince model istenmeyen özet için ayrı sorgu yazıyordu (2026-12-18,
    // "bu haftaki iptaller" sorusunda günlük dağılım: bir tur fazla). Soru toplam isterse ayrı sorguyu talimat zaten söyler.
    private const string PartialListNote = "Liste tek sayfaya sığmıyor; tamamı kullanıcının ekranındaki tabloda ve Excel'de. Sana yalnız ilk "
        + "satırlar verildi. Bu satırlardan toplam ya da dağılım hesaplama; kullanıcı istemediyse ek sorgu da yazma. Kaç kayıt "
        + "olduğunu (totalCount) söyle, özeti devam sorusu olarak öner.";

    // Sipariş listesi ekranda çizildiği hâlde model aynı siparişleri tabloyla yeniden yazıyordu (2026-12-19, "sipariş numarası ve
    // müşteri adlarıyla listele": 10 satırlık tablo + altında 10 kart).
    private static readonly string OrderListNote = "Siparişler cevabının altında kullanıcının ekranında gösteriliyor: birden çok "
        + "sipariş satır satır tabloda (sipariş no, tarih, müşteri, tutar, durum, ödeme; satıra tıklayınca ayrıntı açılır), tek "
        + $"sipariş kartta; en çok {AiChatRenderPayloadBuilder.MaxRenderPayloadOrderCards} sipariş görünür. Bu siparişleri tabloyla "
        + "ya da madde madde yeniden yazma, kullanıcı bu kolonları saymış olsa da. Kaç sipariş olduğunu (totalCount) ve öne çıkan "
        + "bir iki noktayı bir iki cümleyle söyle. Kullanıcı tabloda olmayan bir bilgi (ör. telefon, kargo takip numarası) istediyse "
        + "yalnız o bilgiyi sipariş numarasıyla kısa liste olarak ver.";

    private const string ExcelDownloadHint = "Cevabının altında Excel indir düğmesi çıkar; dosyada listenin tamamı bulunur.";

    // Türkçe harfler \u00FC gibi kaçışla yazılınca aynı metin birkaç kat token tutuyordu; çıktı HTML'e değil modele gider.
    private static readonly JsonSerializerOptions ModelJsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Önizlemenin satır, metin, iç liste ve kayıt başına alan sınırı.</summary>
    private sealed record PreviewLimits(
        int MaxRows, int MaxStringLength, int MaxNestedItems = MaxNestedArrayItems, int MaxProperties = MaxPreviewProperties);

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
        [property: JsonPropertyName("previewNote"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PreviewNote = null,
        [property: JsonPropertyName("preview"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Preview = null,
        [property: JsonPropertyName("previewText"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PreviewText = null);

    internal static string Build(NebimToolExecutionResponse execution)
    {
        if (!execution.Success)
            return JsonSerializer.Serialize(
                new { success = false, toolName = execution.ToolName, error = execution.Error ?? "Tool execution failed." }, ModelJsonOptions);

        if (!string.IsNullOrEmpty(execution.ModelResultJson))
            return execution.ModelResultJson;

        var isModelData = !string.IsNullOrWhiteSpace(execution.ModelDataJson);
        var json = isModelData ? execution.ModelDataJson! : execution.ResponseJson;
        if (string.IsNullOrWhiteSpace(json))
            return JsonSerializer.Serialize(new ToolResultEnvelope(true, execution.ToolName, execution.RowCount, "none", null, null, false), ModelJsonOptions);

        var isPartialList = IsPartialCustomQueryList(execution);
        var limits = isPartialList ? PartialListLimits
            : isModelData ? ModelDataLimits
            : NebimCustomQueryTools.IsCustomQueryTool(execution.ToolName) ? CustomQueryLimits
            : DefaultLimits;

        try
        {
            using var document = JsonDocument.Parse(json);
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
                isPartialList && omittedRowCount > 0 ? PartialListNote
                    : AiChatRenderPayloadBuilder.RendersOrderCards(execution) ? OrderListNote
                    : null,
                Preview: preview,
                PreviewText: previewText), ModelJsonOptions);
        }
        catch (JsonException)
        {
            var isTextTruncated = json.Length > limits.MaxStringLength;
            var fallbackText = isTextTruncated
                ? json[..limits.MaxStringLength] + "..."
                : json;

            return JsonSerializer.Serialize(new ToolResultEnvelope(
                true,
                execution.ToolName,
                execution.RowCount,
                "text",
                null,
                null,
                isTextTruncated,
                PreviewText: fallbackText), ModelJsonOptions);
        }
    }

    /// <summary>
    /// Ekranda tablo olarak gösterilen ve tek sayfaya sığmayan özel sorgu sonucu (toplam &gt; sayfadaki satır). Sığan sonuçta model
    /// bütün satırları görmeye devam eder (24 saat, 31 gün); hazırlık araçlarının (tablo kolonları) sonucu kısaltılmaz.
    /// </summary>
    private static bool IsPartialCustomQueryList(NebimToolExecutionResponse execution)
        => execution is { IsShownOnScreen: true, TotalCount: { } totalCount, RowCount: { } rowCount }
            && totalCount > rowCount
            && NebimCustomQueryTools.IsCustomQueryTool(execution.ToolName)
            && !NebimCustomQueryTools.IsPreparation(execution.ToolName);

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
        var json = JsonSerializer.Serialize(preview, ModelJsonOptions);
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
            var fittingRowCount = CountFittingRows(wrappedRows, MaxPreviewCharacters - JsonSerializer.Serialize(emptyWrapper, ModelJsonOptions).Length);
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
            length += JsonSerializer.Serialize(rows[index], ModelJsonOptions).Length + 1;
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
        // Sınırdaki düz değer olduğu gibi yazılır; yalnız atılan liste / nesne sonucu kesilmiş yapar.
        if (depth >= MaxPreviewDepth && element.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
        {
            isTruncated = true;
            return element.ValueKind == JsonValueKind.Array ? $"Array({element.GetArrayLength()} items)" : "Object(truncated)";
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
                    if (dictionary.Count >= limits.MaxProperties && !isRecordList)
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
                var itemLimit = depth == 0 ? limits.MaxRows : limits.MaxNestedItems;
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
