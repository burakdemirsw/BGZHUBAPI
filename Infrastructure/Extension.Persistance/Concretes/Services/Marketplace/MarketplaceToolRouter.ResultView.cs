using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Sipariş listeleme tool'larında "yalnız sayı / liste" seçimi: kullanıcı sayı sorduysa kayıtlar sohbet ekranında
/// gösterilmez. Parametre tanımlara tek tek yazılmaz, <see cref="OrderListTools"/>'taki tool'lara burada eklenir.
/// </summary>
public partial class MarketplaceToolRouter
{
    internal const string ResultViewArgument = "resultView";
    internal const string ResultViewList = "list";
    private const string ResultViewCount = "count";

    private static readonly HashSet<string> OrderListTools = new(StringComparer.OrdinalIgnoreCase)
    {
        TrendyolGetOrdersTool,
        TrendyolGetOrdersByDateTool,
        IkasGetOrdersTool,
        TicimaxGetOrdersTool,
        HepsiburadaGetOrderListTool,
        ShopifyGetOrderListTool,
        BeymenGetOrdersTool,
        BoynerGetOrdersTool,
        CicekSepetiGetOrdersTool,
        ModanisaGetOrdersTool,
        IdeasoftGetOrdersTool,
        N11ToolNames.GetOrders,
        IdefixToolNames.GetOrders
    };

    /// <summary>Kayıt değil özet dönen tool'lar: cevap yazıyla verilir, ekrana kart / tablo çizilmez.</summary>
    private static readonly HashSet<string> SummaryTools = new(StringComparer.OrdinalIgnoreCase) { TrendyolGetOrderSummaryTool };

    // Sağlayıcıların sayfalı yanıtta toplam kayıt sayısı için kullandığı alanlar (büyük / küçük harf duyarsız).
    private static readonly string[] TotalCountPropertyNames = ["totalElements", "totalCount", "total"];

    /// <summary>
    /// Sipariş listeleme tool'una zorunlu <c>resultView</c> parametresini ekler; diğer tool'lar olduğu gibi döner.
    /// Tanımlar paylaşılabildiğinden var olan nesne değiştirilmez, kopyası verilir.
    /// </summary>
    private static OpenAiTool WithResultView(OpenAiTool tool)
    {
        if (!OrderListTools.Contains(tool.Name))
            return tool;

        var properties = new Dictionary<string, OpenAiPropertyDefinition>(tool.Parameters?.Properties ?? new())
        {
            [ResultViewArgument] = new()
            {
                Type = "string",
                Enum = [ResultViewList, ResultViewCount],
                Description = "Kullanıcı ne istiyor? count: yalnız sayı (kaç, adet, toplam); siparişler ekranda gösterilmez. "
                    + "list: siparişleri görmek istiyor (listele, göster, hangileri); ekranda ilk 10 kayıt gösterilir."
            }
        };

        return new OpenAiTool
        {
            Type = tool.Type,
            Name = tool.Name,
            Description = tool.Description,
            Parameters = new OpenAiFunctionParameters
            {
                Type = tool.Parameters?.Type ?? "object",
                Properties = properties,
                Required = [.. tool.Parameters?.Required ?? [], ResultViewArgument]
            }
        };
    }

    /// <summary>
    /// Sonuca toplam kayıt sayısını ve kayıtların ekranda gösterilip gösterilmeyeceğini yazar.
    /// </summary>
    private static MarketplaceToolResult ApplyResultView(string toolName, string argumentsJson, MarketplaceToolResult result)
    {
        if (!result.Success)
            return result;

        if (SummaryTools.Contains(toolName))
            return result with { IsShownOnScreen = false };

        if (!OrderListTools.Contains(toolName))
            return result;

        return result with
        {
            TotalCount = result.TotalCount ?? ReadTotalCount(result.DataJson),
            IsShownOnScreen = !IsCountRequested(argumentsJson)
        };
    }

    private static bool IsCountRequested(string argumentsJson)
        => string.Equals(ReadRootValue(argumentsJson, [ResultViewArgument]), ResultViewCount, StringComparison.OrdinalIgnoreCase);

    private static int? ReadTotalCount(string? dataJson)
        => int.TryParse(ReadRootValue(dataJson, TotalCountPropertyNames), NumberStyles.Integer, CultureInfo.InvariantCulture, out var totalCount)
            ? totalCount
            : null;

    /// <summary>
    /// JSON kökündeki ilk eşleşen alanı metin olarak okur; alan yoksa, kök nesne değilse ya da JSON geçersizse null.
    /// </summary>
    private static string? ReadRootValue(string? json, IReadOnlyCollection<string> propertyNames)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (propertyNames.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                    return property.Value.ToString();
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
