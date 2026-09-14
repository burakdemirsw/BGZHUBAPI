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
    private const string MngGetPackageStatusTool = "mng_get_package_status";
    private const string HepsijetGetTrackingTool = "hepsijet_get_tracking";
    private const string YurticiGetTrackingTool = "yurtici_get_tracking";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ITrendyolService _trendyolService;
    private readonly ITicimaxService _ticimaxService;
    private readonly IIkasService _ikasService;
    private readonly IHepsiburadaService _hepsiburadaService;
    private readonly IMngCargoService _mngCargoService;
    private readonly IHepsijetCargoService _hepsijetCargoService;
    private readonly IYurticiCargoService _yurticiCargoService;

    public MarketplaceToolRouter(
        ITrendyolService trendyolService,
        ITicimaxService ticimaxService,
        IIkasService ikasService,
        IHepsiburadaService hepsiburadaService,
        IMngCargoService mngCargoService,
        IHepsijetCargoService hepsijetCargoService,
        IYurticiCargoService yurticiCargoService)
    {
        _trendyolService = trendyolService;
        _ticimaxService = ticimaxService;
        _ikasService = ikasService;
        _hepsiburadaService = hepsiburadaService;
        _mngCargoService = mngCargoService;
        _hepsijetCargoService = hepsijetCargoService;
        _yurticiCargoService = yurticiCargoService;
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
            MarketplaceProviders.MngCargo => [BuildMngPackageStatusTool()],
            MarketplaceProviders.HepsijetCargo => [BuildHepsijetTrackingTool()],
            MarketplaceProviders.YurticiCargo => [BuildYurticiTrackingTool()],
            "mng" => [BuildMngPackageStatusTool()],
            "mng_kargo" => [BuildMngPackageStatusTool()],
            "hepsijet" => [BuildHepsijetTrackingTool()],
            "hepsijet_kargo" => [BuildHepsijetTrackingTool()],
            "yurtici" => [BuildYurticiTrackingTool()],
            "yk" => [BuildYurticiTrackingTool()],
            "yurtici_kargo" => [BuildYurticiTrackingTool()],
            _ => []
        };
    }

    public bool CanHandle(string toolName)
    {
        return toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(MngGetPackageStatusTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase);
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
            return await _trendyolService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(TicimaxGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxOrderQuery>(payload) ?? new TicimaxOrderQuery();
            return await _ticimaxService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IkasOrderQuery>(payload) ?? new IkasOrderQuery();
            return await _ikasService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaOrderQuery>(payload) ?? new HepsiburadaOrderQuery();
            return await _hepsiburadaService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(MngGetPackageStatusTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<MngPackageStatusQuery>(payload) ?? new MngPackageStatusQuery();
            return await _mngCargoService.GetPackageStatusAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsijetTrackingQuery>(payload) ?? new HepsijetTrackingQuery();
            return await _hepsijetCargoService.GetTrackingAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<YurticiTrackingQuery>(payload) ?? new YurticiTrackingQuery();
            return await _yurticiCargoService.GetTrackingAsync(companyId, query, cancellationToken);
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
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası (opsiyonel). Doluysa paket bazlı sorgu yapılır." },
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

    private static OpenAiTool BuildMngPackageStatusTool()
        => new()
        {
            Type = "function",
            Name = MngGetPackageStatusTool,
            Description = "MNG Kargo gönderi durumunu çeker. Gerekli ayarlar: api_key, api_secret, customer_number, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["shipmentId"] = new() { Type = "string", Description = "MNG shipmentId değeri (zorunlu)." }
                },
                Required = ["shipmentId"]
            }
        };

    private static OpenAiTool BuildHepsijetTrackingTool()
        => new()
        {
            Type = "function",
            Name = HepsijetGetTrackingTool,
            Description = "Hepsijet gönderi takip bilgisini barkod ile çeker. Gerekli ayarlar: username, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["barcode"] = new() { Type = "string", Description = "Takip sorgusunda kullanılacak gönderi barkodu (zorunlu)." }
                },
                Required = ["barcode"]
            }
        };

    private static OpenAiTool BuildYurticiTrackingTool()
        => new()
        {
            Type = "function",
            Name = YurticiGetTrackingTool,
            Description = "Yurtiçi Kargo gönderi takip bilgisini çeker. Gerekli ayarlar: username, password, ws_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["cargoBarcode"] = new() { Type = "string", Description = "Yurtiçi takipte kullanılacak kargo barkodu (zorunlu)." }
                },
                Required = ["cargoBarcode"]
            }
        };
}
