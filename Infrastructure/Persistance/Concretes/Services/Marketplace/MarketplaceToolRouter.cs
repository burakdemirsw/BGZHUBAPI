using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services;
using Application.Services.Marketplace;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Nebim dışı pazaryeri function tool yönlendiricisi.
/// </summary>
public class MarketplaceToolRouter : IMarketplaceToolRouter
{
    private const string TrendyolGetOrdersTool = "trendyol_get_orders";
    private const string TicimaxGetOrdersTool = "ticimax_get_orders";
    private const string IkasGetOrdersTool = "ikas_get_orders";
    private const string HepsiburadaGetOrdersTool = "hepsiburada_get_orders";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ITrendyolQueryService _trendyolQueryService;
    private readonly ITicimaxQueryService _ticimaxQueryService;
    private readonly IIkasQueryService _ikasQueryService;
    private readonly IHepsiburadaQueryService _hepsiburadaQueryService;

    public MarketplaceToolRouter(
        ITrendyolQueryService trendyolQueryService,
        ITicimaxQueryService ticimaxQueryService,
        IIkasQueryService ikasQueryService,
        IHepsiburadaQueryService hepsiburadaQueryService)
    {
        _trendyolQueryService = trendyolQueryService;
        _ticimaxQueryService = ticimaxQueryService;
        _ikasQueryService = ikasQueryService;
        _hepsiburadaQueryService = hepsiburadaQueryService;
    }

    public IReadOnlyList<OpenAiTool> GetTools(string providerCode)
    {
        if (string.IsNullOrWhiteSpace(providerCode))
            return [];

        return providerCode.Trim().ToLowerInvariant() switch
        {
            MarketplaceProviders.Trendyol => [BuildTrendyolOrdersTool()],
            MarketplaceProviders.Ticimax => [BuildTicimaxOrdersTool()],
            MarketplaceProviders.Ikas => [BuildIkasOrdersTool()],
            MarketplaceProviders.Hepsiburada => [BuildHepsiburadaOrdersTool()],
            _ => []
        };
    }

    public bool CanHandle(string toolName)
    {
        return toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<MarketplaceToolResult> ExecuteToolAsync(
        Guid companyId,
        string toolName,
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(toolName))
            return MarketplaceToolResult.Fail("unknown", string.Empty, "Tool adı zorunludur.");

        var payload = string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson;

        if (toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            return await _trendyolQueryService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(TicimaxGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxOrderQuery>(payload) ?? new TicimaxOrderQuery();
            return await _ticimaxQueryService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IkasOrderQuery>(payload) ?? new IkasOrderQuery();
            return await _ikasQueryService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaOrderQuery>(payload) ?? new HepsiburadaOrderQuery();
            return await _hepsiburadaQueryService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        return MarketplaceToolResult.Fail("unknown", toolName, "Marketplace tool bulunamadı.");
    }

    private static T? DeserializeOrDefault<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static OpenAiTool BuildTrendyolOrdersTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrdersTool,
            Description = "Trendyol siparişlerini çeker (select). Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["status"] = new() { Type = "string", Description = "Sipariş durumu (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildTicimaxOrdersTool()
        => new()
        {
            Type = "function",
            Name = TicimaxGetOrdersTool,
            Description = "Ticimax siparişlerini SelectSiparis operasyonu ile çeker (select). Gerekli ayarlar: siteurl, web_service_code.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderId"] = new() { Type = "integer", Description = "Sipariş ID (opsiyonel)." },
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 25." }
                }
            }
        };

    private static OpenAiTool BuildIkasOrdersTool()
        => new()
        {
            Type = "function",
            Name = IkasGetOrdersTool,
            Description = "İkas siparişlerini çeker (select). Gerekli ayarlar: store_name, api_key, api_secret, authorized_app_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["customerEmail"] = new() { Type = "string", Description = "Müşteri e-posta (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildHepsiburadaOrdersTool()
        => new()
        {
            Type = "function",
            Name = HepsiburadaGetOrdersTool,
            Description = "Hepsiburada siparişlerini çeker (select). Gerekli ayarlar: seller_id, api_key, user_agent.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["offset"] = new() { Type = "integer", Description = "Ofset. Varsayılan 0." },
                    ["limit"] = new() { Type = "integer", Description = "Limit. Varsayılan 50." }
                }
            }
        };
}
