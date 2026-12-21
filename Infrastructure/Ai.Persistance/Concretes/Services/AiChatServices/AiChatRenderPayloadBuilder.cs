using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.Chat;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;
using Ai.Persistance.Concretes.Services.Reports;
using TicimaxOrderService;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Model yanıtı ve tool çıktılarından frontend'in render edeceği blokları (metin, tablo, görsel,
/// sipariş/kargo kartı) ve kalıcı render payload'ını üretir.
/// </summary>
internal static class AiChatRenderPayloadBuilder
{
    internal const string MarketplaceSelectRouteType = "marketplace_select";

    private const int MaxRenderPayloadTableRows = 10;
    internal const int MaxRenderPayloadOrderCards = 10;

    private static readonly JsonSerializerOptions MarketplaceJsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static readonly HashSet<string> ImagePropertyNames =
    [
        "image", "images", "imageurl", "image_url", "additionalimages", "thumbnail", "thumbnailurl",
        "thumbnail_url", "photo", "photourl", "picture", "pictureurl"
    ];

    private static readonly HashSet<string> CaptionPropertyNames =
    [
        "name", "title", "productname", "product_name", "description", "itemcode", "productcode"
    ];

    /// <summary>
    /// Render sonucu: hem API yanıtında hem de Message.RenderPayloadJson'da kullanılır.
    /// </summary>
    internal sealed record RenderResult(AiChatRenderPayload Payload, string Json)
    {
        public string ResponseType => Payload.ResponseType;
        public List<AiChatContentBlock>? Blocks => Payload.Blocks;
        public List<AiChatToolPayload>? ToolPayloads => Payload.ToolPayloads;
        public bool HasImage => Payload.HasImage;
        public string? ImageUrl => Payload.ImageUrl;
        public bool HasExcel => Payload.HasExcel;
        public string? ExcelUrl => Payload.ExcelUrl;
    }

    internal static RenderResult Build(
        string? finalResponse,
        List<NebimToolExecutionResponse> toolExecutions,
        List<string>? followUpQuestions = null,
        bool isChartRequested = false,
        List<AiAnswerSource>? sources = null,
        AiChatRunSummary? summary = null,
        List<AiChatMemoryNote>? memories = null)
    {
        // Yalnızca son başarılı tool çıktısı görselleştirilir; ara adımlar modele özet olarak verilmiştir.
        var renderExecutions = SelectRenderToolExecutions(toolExecutions);
        var blocks = BuildResponseBlocks(finalResponse, renderExecutions)
            .ConvertAll(block => block.Table is { } table ? block with { Table = AiChatChartBuilder.Open(table, isChartRequested) } : block);
        var primaryImage = blocks
            .Where(block => block.Images is { Count: > 0 })
            .SelectMany(block => block.Images!)
            .FirstOrDefault();

        var hasList = blocks.Exists(block => block.Orders is { Count: > 0 } || block.Table is not null);
        var export = hasList ? AiChatExportSourceBuilder.Build(renderExecutions.LastOrDefault(), toolExecutions) : null;

        var payload = new AiChatRenderPayload(
            ResolveResponseType(blocks),
            blocks,
            BuildToolPayloads(renderExecutions),
            primaryImage is not null,
            primaryImage?.Url,
            HasExcel: export is not null,
            ExcelUrl: null,
            export,
            ReadReport(renderExecutions.LastOrDefault()),
            followUpQuestions is { Count: > 0 } ? followUpQuestions : null,
            sources,
            summary,
            memories);

        return new RenderResult(payload, JsonSerializer.Serialize(payload));
    }

    /// <summary>
    /// JSON kökünden tablo verisi çıkarır.
    /// </summary>
    private static AiChatTableData? TryBuildTableData(JsonElement rootElement, int? rowCount, int maxRows)
    {
        return TryResolveTableSource(rootElement, out var arrayElement)
            ? BuildTableFromArray(arrayElement, rowCount, maxRows)
            : null;
    }

    /// <summary>Özel raporun tarifi; başka aracın sonucunda null.</summary>
    private static AiChatReport? ReadReport(NebimToolExecutionResponse? execution)
        => execution is { RouteType: AiReportChatResponse.RouteType, ArgumentsJson: { } reportJson }
            ? JsonSerializer.Deserialize<AiChatReport>(reportJson)
            : null;

    private static List<NebimToolExecutionResponse> SelectRenderToolExecutions(List<NebimToolExecutionResponse> toolExecutions)
    {
        var lastSuccessful = toolExecutions
            .LastOrDefault(execution => execution.Success && !string.IsNullOrWhiteSpace(execution.ResponseJson));

        // Kullanıcı yalnız sayı / özet sorduysa kayıt çizilmez; cevap metindedir.
        return lastSuccessful is null or { IsShownOnScreen: false } ? [] : [lastSuccessful];
    }

    private static List<AiChatContentBlock> BuildResponseBlocks(string? finalResponse, List<NebimToolExecutionResponse> toolExecutions)
    {
        var blocks = new List<AiChatContentBlock>();
        var order = 1;

        if (!string.IsNullOrWhiteSpace(finalResponse))
            blocks.Add(new AiChatContentBlock(Type: "text", Title: "Özet", Order: order++, Text: finalResponse));

        foreach (var execution in toolExecutions)
            AppendStructuredBlocks(blocks, execution, ref order);

        return blocks;
    }

    private static void AppendStructuredBlocks(List<AiChatContentBlock> blocks, NebimToolExecutionResponse execution, ref int order)
    {
        if (!execution.Success || string.IsNullOrWhiteSpace(execution.ResponseJson))
            return;

        if (execution.RouteType == AiReportChatResponse.RouteType)
        {
            var report = ReadReport(execution);
            blocks.Add(new AiChatContentBlock(
                Type: AiReportChatResponse.RouteType,
                Title: report?.Title,
                Order: order++,
                Table: JsonSerializer.Deserialize<AiChatTableData>(execution.ResponseJson),
                TotalCount: execution.TotalCount,
                SavedReportId: report?.SavedReportId));
            return;
        }

        // Sipariş/kargo kartı üretilebiliyorsa ham tablo yerine tek tip kart gösterilir.
        if (string.Equals(execution.RouteType, MarketplaceSelectRouteType, StringComparison.OrdinalIgnoreCase))
        {
            var orderCards = TryBuildMarketplaceOrderCards(execution.ToolName, execution.ResponseJson);
            if (orderCards is { Count: > 0 })
            {
                blocks.Add(new AiChatContentBlock(
                    Type: "order",
                    Title: execution.DisplayName,
                    Order: order++,
                    Orders: orderCards.Take(MaxRenderPayloadOrderCards).ToList(),
                    TotalCount: Math.Max(execution.TotalCount ?? 0, orderCards.Count)));
                return;
            }

            var cargoCards = TryBuildCargoTrackingCards(execution.ToolName, execution.ResponseJson);
            if (cargoCards is { Count: > 0 })
            {
                blocks.Add(new AiChatContentBlock(Type: "cargo", Title: execution.DisplayName, Order: order++, Cargos: cargoCards));
                return;
            }
        }

        try
        {
            using var document = JsonDocument.Parse(execution.ResponseJson);

            var table = TryBuildTableData(document.RootElement, execution.TotalCount ?? execution.RowCount, MaxRenderPayloadTableRows);
            if (table is not null)
                blocks.Add(new AiChatContentBlock(Type: "table", Title: execution.DisplayName, Order: order++, Table: table));

            var images = ExtractImages(document.RootElement);
            if (images.Count > 0)
            {
                blocks.Add(new AiChatContentBlock(
                    Type: images.Count == 1 ? "image" : "imageGallery",
                    Title: execution.DisplayName,
                    Order: order++,
                    Images: images));
            }
        }
        catch (JsonException)
        {
            // Geçersiz JSON: yapısal blok üretilmez, metin bloğu yeterlidir.
        }
    }

    /// <summary>
    /// Sonuç ekranda sipariş olarak çizilir mi (birden çok sipariş satır satır tabloda, tek sipariş kartta). Model aynı siparişleri
    /// cevabında yeniden yazmasın diye önizlemeye not düşülür (<see cref="AiToolResultPreviewBuilder"/>).
    /// </summary>
    internal static bool RendersOrderCards(NebimToolExecutionResponse execution)
        => execution is { Success: true, IsShownOnScreen: true }
            && string.Equals(execution.RouteType, MarketplaceSelectRouteType, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(execution.ResponseJson)
            && TryBuildMarketplaceOrderCards(execution.ToolName, execution.ResponseJson) is { Count: > 0 };

    /// <summary>
    /// Pazaryeri tool çıktısını sağlayıcıya özgü modele çözüp ortak sipariş kartlarına dönüştürür.
    /// Desteklenmeyen tool veya çözümlenemeyen JSON için null döner.
    /// </summary>
    private static List<MarketplaceOrderCard>? TryBuildMarketplaceOrderCards(string toolName, string responseJson)
    {
        try
        {
            switch (toolName.ToLowerInvariant())
            {
                case "hepsiburada_get_orders":
                    return JsonSerializer.Deserialize<HepsiburadaOrderListResponse>(responseJson, MarketplaceJsonOptions)?
                        .Items.Select(item => item.ToOrderCard()).ToList();

                case "trendyol_get_orders":
                case "trendyol_get_orders_by_date":
                case "trendyol_get_order_by_order_number":
                case "trendyol_get_order_by_package_number":
                    return JsonSerializer.Deserialize<TrendyolOrderResponse>(responseJson, MarketplaceJsonOptions)?
                        .Content.Select(o => o.ToOrderCard()).ToList();

                case "ikas_get_orders":
                    return JsonSerializer.Deserialize<List<IkasOrder>>(responseJson, MarketplaceJsonOptions)?
                        .Select(o => o.ToOrderCard()).ToList();

                case "shopify_get_orders":
                    var shopifyOrder = JsonSerializer.Deserialize<ShopifyChatOrder>(responseJson, MarketplaceJsonOptions);
                    return shopifyOrder is { Id: not null } ? [shopifyOrder.ToOrderCard()] : null;

                case "shopify_get_order_list":
                    return JsonSerializer.Deserialize<ShopifyChatOrderPage>(responseJson, MarketplaceJsonOptions)?
                        .Orders?.Select(o => o.ToOrderCard()).ToList();

                case "ticimax_get_order_by_order_id":
                case "ticimax_get_order_by_order_number":
                    var ticimaxOrder = JsonSerializer.Deserialize<WebSiparis>(responseJson, MarketplaceJsonOptions);
                    return ticimaxOrder is null ? null : [ticimaxOrder.ToOrderCard()];

                default:
                    return null;
            }
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Kargo tool çıktısını sağlayıcıya özgü modele çözüp ortak gönderi kartlarına dönüştürür.
    /// </summary>
    private static List<CargoTrackingCard>? TryBuildCargoTrackingCards(string toolName, string responseJson)
    {
        try
        {
            return toolName.ToLowerInvariant() switch
            {
                "dhl_get_package_status" => JsonSerializer.Deserialize<DhlPackageStatusResponse>(responseJson, MarketplaceJsonOptions)?.ToTrackingCards(),
                "hepsijet_get_tracking" => JsonSerializer.Deserialize<HepsijetTrackingData>(responseJson, MarketplaceJsonOptions)?.ToTrackingCards(),
                "yurtici_get_tracking" => JsonSerializer.Deserialize<YurticiTrackingResponse>(responseJson, MarketplaceJsonOptions)?.ToTrackingCards(),
                "aras_get_tracking" => JsonSerializer.Deserialize<ArasTrackingResponse>(responseJson, MarketplaceJsonOptions)?.ToTrackingCards(),
                "surat_get_tracking" => JsonSerializer.Deserialize<SuratTrackingResponse>(responseJson, MarketplaceJsonOptions)?.ToTrackingCards(),
                _ => null
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryResolveTableSource(JsonElement rootElement, out JsonElement arrayElement)
    {
        if (rootElement.ValueKind == JsonValueKind.Array)
        {
            arrayElement = rootElement;
            return true;
        }

        if (AiToolResultCollection.FindListPropertyName(rootElement) is { } listPropertyName)
        {
            arrayElement = rootElement.GetProperty(listPropertyName);
            return true;
        }

        arrayElement = default;
        return false;
    }

    private static AiChatTableData? BuildTableFromArray(JsonElement arrayElement, int? rowCount, int maxRows)
    {
        var items = arrayElement.EnumerateArray().Take(maxRows).ToList();
        if (items.Count == 0)
            return null;

        var totalRowCount = rowCount ?? arrayElement.GetArrayLength();
        var isTruncated = totalRowCount > items.Count;

        if (!items.All(item => item.ValueKind == JsonValueKind.Object))
        {
            var scalarRows = items
                .Select(item => new Dictionary<string, string?> { ["Value"] = FormatCellValue(item) })
                .ToList();

            return new AiChatTableData(["Value"], scalarRows, totalRowCount, isTruncated);
        }

        var columns = new List<string>();
        var knownColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in items.SelectMany(item => item.EnumerateObject()))
        {
            if (knownColumns.Add(property.Name))
                columns.Add(property.Name);
        }

        var rows = items
            .Select(item => columns.ToDictionary(
                column => column,
                column => TryGetPropertyIgnoreCase(item, column, out var value) ? FormatCellValue(value) : null,
                StringComparer.OrdinalIgnoreCase))
            .ToList();

        return new AiChatTableData(columns, rows, totalRowCount, isTruncated, Chart: AiChatChartBuilder.Build(arrayElement, totalRowCount));
    }

    private static string? FormatCellValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.False => bool.FalseString,
            JsonValueKind.True => bool.TrueString,
            _ => value.GetRawText()
        };
    }

    private static List<AiChatImageData> ExtractImages(JsonElement rootElement)
    {
        var images = new List<AiChatImageData>();
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectImages(rootElement, images, seenUrls, null);
        return images;
    }

    private static void CollectImages(JsonElement element, List<AiChatImageData> images, HashSet<string> seenUrls, string? inheritedCaption)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var caption = TryResolveCaption(element) ?? inheritedCaption;

                foreach (var property in element.EnumerateObject())
                {
                    if (ImagePropertyNames.Contains(property.Name))
                        AddImagesFromValue(property.Value, caption, images, seenUrls);
                    else if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                        CollectImages(property.Value, images, seenUrls, caption);
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectImages(item, images, seenUrls, inheritedCaption);
                break;
        }
    }

    private static void AddImagesFromValue(JsonElement value, string? caption, List<AiChatImageData> images, HashSet<string> seenUrls)
    {
        IEnumerable<JsonElement> candidates = value.ValueKind switch
        {
            JsonValueKind.String => [value],
            JsonValueKind.Array => value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String),
            _ => []
        };

        foreach (var candidate in candidates)
        {
            var url = candidate.GetString();
            if (IsAbsoluteUrl(url) && seenUrls.Add(url!))
                images.Add(new AiChatImageData(url!, caption, caption));
        }
    }

    private static string? TryResolveCaption(JsonElement element)
    {
        foreach (var propertyName in CaptionPropertyNames)
        {
            if (TryGetPropertyIgnoreCase(element, propertyName, out var propertyValue) && propertyValue.ValueKind == JsonValueKind.String)
                return propertyValue.GetString();
        }

        return null;
    }

    private static bool IsAbsoluteUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement propertyValue)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
            {
                propertyValue = property.Value;
                return true;
            }
        }

        propertyValue = default;
        return false;
    }

    private static string ResolveResponseType(List<AiChatContentBlock> blocks)
    {
        var structuredTypes = blocks
            .Where(block => !block.Type.Equals("text", StringComparison.OrdinalIgnoreCase))
            .Select(block => block.Type)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return structuredTypes.Count switch
        {
            0 => "text",
            1 => structuredTypes[0],
            _ => "mixed"
        };
    }

    /// <summary>
    /// Çalışan tool'un özeti. Ham yanıt mesaja yazılmaz: ekran kullanmaz, mesajı büyütür ve gösterilmeyen müşteri bilgisini taşır.
    /// </summary>
    private static List<AiChatToolPayload> BuildToolPayloads(List<NebimToolExecutionResponse> toolExecutions)
    {
        return toolExecutions
            .Select(execution => new AiChatToolPayload(
                execution.Success,
                execution.ToolName,
                execution.QueryKey,
                execution.RouteType,
                null,
                execution.RowCount,
                execution.DurationMs,
                execution.Error))
            .ToList();
    }
}
