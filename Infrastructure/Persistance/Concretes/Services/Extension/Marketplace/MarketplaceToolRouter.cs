using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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
    private const string TrendyolGetOrdersByDateTool = "trendyol_get_orders_by_date";
    private const string TrendyolGetOrderByOrderNumberTool = "trendyol_get_order_by_order_number";
    private const string TrendyolGetOrderByPackageNumberTool = "trendyol_get_order_by_package_number";
    private const string BeymenGetOrdersTool = "beymen_get_orders";
    private const string BoynerGetOrdersTool = "boyner_get_orders";
    private const string TicimaxGetOrderByOrderIdTool = "ticimax_get_order_by_order_id";
    private const string TicimaxGetOrderByOrderNumberTool = "ticimax_get_order_by_order_number";
    private const string IdeasoftGetOrdersTool = "ideasoft_get_orders";
    private const string ShopifyGetOrdersTool = "shopify_get_orders";
    private const string IkasGetOrdersTool = "ikas_get_orders";
    private const string HepsiburadaGetOrdersTool = "hepsiburada_get_orders";
    private const string MngGetPackageStatusTool = "mng_get_package_status";
    private const string HepsijetGetTrackingTool = "hepsijet_get_tracking";
    private const string YurticiGetTrackingTool = "yurtici_get_tracking";
    private const string ArasGetTrackingTool = "aras_get_tracking";
    private const string SuratGetTrackingTool = "surat_get_tracking";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly Dictionary<string, string> ProviderCodeAliases = new(StringComparer.Ordinal)
    {
        ["ikas"] = "ikas",
        ["trendyol"] = "trendyol",
        ["ticimax"] = "ticimax",
        ["beymen"] = "beymen",
        ["boyner"] = "boyner",
        ["ideasoft"] = "ideasoft",
        ["shopify"] = "shopify",
        ["hepsiburada"] = "hepsiburada",
        ["mng"] = "mngcargo",
        ["mngkargo"] = "mngcargo",
        ["mngcargo"] = "mngcargo",
        ["hepsijet"] = "hepsijetcargo",
        ["hepsijetkargo"] = "hepsijetcargo",
        ["hepsijetcargo"] = "hepsijetcargo",
        ["yurtici"] = "yurticicargo",
        ["yurticikargo"] = "yurticicargo",
        ["yurticicargo"] = "yurticicargo",
        ["aras"] = "arascargo",
        ["araskargo"] = "arascargo",
        ["arascargo"] = "arascargo",
        ["surat"] = "suratcargo",
        ["suratkargo"] = "suratcargo",
        ["suratcargo"] = "suratcargo"
    };

    private readonly ITrendyolService _trendyolService;
    private readonly IBeymenService _beymenService;
    private readonly IBoynerService _boynerService;
    private readonly ITicimaxService _ticimaxService;
    private readonly IIdeasoftService _ideasoftService;
    private readonly IIkasService _ikasService;
    private readonly IShopifyService _shopifyService;
    private readonly IHepsiburadaService _hepsiburadaService;
    private readonly IMngCargoService _mngCargoService;
    private readonly IHepsijetCargoService _hepsijetCargoService;
    private readonly IYurticiCargoService _yurticiCargoService;
    private readonly IArasCargoService _arasCargoService;
    private readonly ISuratCargoService _suratCargoService;
    private readonly IExtensionRequestLogContextAccessor _extensionRequestLogContextAccessor;

    public MarketplaceToolRouter(
        ITrendyolService trendyolService,
        IBeymenService beymenService,
        IBoynerService boynerService,
        ITicimaxService ticimaxService,
        IIdeasoftService ideasoftService,
        IIkasService ikasService,
        IShopifyService shopifyService,
        IHepsiburadaService hepsiburadaService,
        IMngCargoService mngCargoService,
        IHepsijetCargoService hepsijetCargoService,
        IYurticiCargoService yurticiCargoService,
        IArasCargoService arasCargoService,
        ISuratCargoService suratCargoService,
        IExtensionRequestLogContextAccessor extensionRequestLogContextAccessor)
    {
        _trendyolService = trendyolService;
        _beymenService = beymenService;
        _boynerService = boynerService;
        _ticimaxService = ticimaxService;
        _ideasoftService = ideasoftService;
        _ikasService = ikasService;
        _shopifyService = shopifyService;
        _hepsiburadaService = hepsiburadaService;
        _mngCargoService = mngCargoService;
        _hepsijetCargoService = hepsijetCargoService;
        _yurticiCargoService = yurticiCargoService;
        _arasCargoService = arasCargoService;
        _suratCargoService = suratCargoService;
        _extensionRequestLogContextAccessor = extensionRequestLogContextAccessor;
    }

    public IReadOnlyList<OpenAiTool> GetTools(string providerCode)
    {
        var canonicalCode = ResolveCanonicalProviderCode(providerCode);
        if (canonicalCode is null)
            return [];

        return canonicalCode switch
        {
            "ikas" => [BuildIkasOrdersTool()],
            "trendyol" =>
            [
                BuildTrendyolOrdersTool(),
                BuildTrendyolOrdersByDateTool(),
                BuildTrendyolOrderByOrderNumberTool(),
                BuildTrendyolOrderByPackageNumberTool()
            ],
            "ticimax" =>
            [
                BuildTicimaxOrderByOrderIdTool(),
                BuildTicimaxOrderByOrderNumberTool()
            ],
            "beymen" => [BuildBeymenOrdersTool()],
            "boyner" => [BuildBoynerOrdersTool()],
            "ideasoft" => [BuildIdeasoftOrdersTool()],
            "shopify" => [BuildShopifyOrdersTool()],
            "hepsiburada" => [BuildHepsiburadaOrdersTool()],
            "mngcargo" => [BuildMngPackageStatusTool()],
            "hepsijetcargo" => [BuildHepsijetTrackingTool()],
            "yurticicargo" => [BuildYurticiTrackingTool()],
            "arascargo" => [BuildArasTrackingTool()],
            "suratcargo" => [BuildSuratTrackingTool()],
            _ => []
        };
    }

    /// <summary>
    /// Extension kodunu / mention takma adını router'ın tanıdığı kanonik provider koduna çevirir.
    /// </summary>
    private static string? ResolveCanonicalProviderCode(string providerCode)
    {
        var normalized = NormalizeProviderCode(providerCode);
        if (string.IsNullOrEmpty(normalized))
            return null;

        return ProviderCodeAliases.TryGetValue(normalized, out var canonicalCode)
            ? canonicalCode
            : null;
    }

    private static string NormalizeProviderCode(string providerCode)
    {
        if (string.IsNullOrWhiteSpace(providerCode))
            return string.Empty;

        var decomposed = providerCode.Trim().TrimStart('@').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    public bool CanHandle(string toolName)
    {
        return toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrdersByDateTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByPackageNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BeymenGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(BoynerGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrderByOrderIdTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IdeasoftGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(ShopifyGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(MngGetPackageStatusTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(ArasGetTrackingTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(SuratGetTrackingTool, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<MarketplaceToolResult> ExecuteToolAsync(
        Guid companyId,
        string toolName,
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(toolName))
            return MarketplaceToolResult.Fail("unknown", string.Empty, "Tool adı zorunludur.");

        var providerCode = ResolveProviderCodeByToolName(toolName);
        _extensionRequestLogContextAccessor.Set(companyId, providerCode, toolName);
        try
        {
            return await ExecuteToolCoreAsync(companyId, toolName, argumentsJson, cancellationToken);
        }
        finally
        {
            _extensionRequestLogContextAccessor.Clear();
        }
    }

    private static string ResolveProviderCodeByToolName(string toolName)
    {
        if (toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrdersByDateTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TrendyolGetOrderByPackageNumberTool, StringComparison.OrdinalIgnoreCase))
            return "trendyol";

        if (toolName.Equals(BeymenGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "beymen";

        if (toolName.Equals(BoynerGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "boyner";

        if (toolName.Equals(TicimaxGetOrderByOrderIdTool, StringComparison.OrdinalIgnoreCase)
            || toolName.Equals(TicimaxGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase))
            return "ticimax";

        if (toolName.Equals(IdeasoftGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "ideasoft";

        if (toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "ikas";

        if (toolName.Equals(ShopifyGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "shopify";

        if (toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase))
            return "hepsiburada";

        if (toolName.Equals(MngGetPackageStatusTool, StringComparison.OrdinalIgnoreCase))
            return "mngcargo";

        if (toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "hepsijetcargo";

        if (toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "yurticicargo";

        if (toolName.Equals(ArasGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "arascargo";

        if (toolName.Equals(SuratGetTrackingTool, StringComparison.OrdinalIgnoreCase))
            return "suratcargo";

        return "unknown";
    }

    private async Task<MarketplaceToolResult> ExecuteToolCoreAsync(
        Guid companyId,
        string toolName,
        string argumentsJson,
        CancellationToken cancellationToken)
    {
        var payload = string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson;

        if (toolName.Equals(TrendyolGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            return await _trendyolService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(TrendyolGetOrdersByDateTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            if (!query.StartDate.HasValue || !query.EndDate.HasValue)
                return MarketplaceToolResult.Fail("trendyol", TrendyolGetOrdersByDateTool, "startDate ve endDate zorunludur.");

            return await _trendyolService.GetOrdersByDateRangeAsync(
                companyId,
                query.StartDate.Value,
                query.EndDate.Value,
                query.Page,
                query.Size,
                query.Status,
                cancellationToken);
        }

        if (toolName.Equals(TrendyolGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            return await _trendyolService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber ?? string.Empty, cancellationToken);
        }

        if (toolName.Equals(TrendyolGetOrderByPackageNumberTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderQuery>(payload) ?? new TrendyolOrderQuery();
            return await _trendyolService.GetOrderByPackageNumberAsync(companyId, query.PackageNumber ?? string.Empty, cancellationToken);
        }

        if (toolName.Equals(BeymenGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<BeymenOrderQuery>(payload) ?? new BeymenOrderQuery();
            return await _beymenService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(BoynerGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<BoynerOrderQuery>(payload) ?? new BoynerOrderQuery();
            var result = await _boynerService.GetOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok(
                "boyner",
                BoynerGetOrdersTool,
                JsonSerializer.Serialize(result),
                result?.Content.Count ?? 0);
        }

        if (toolName.Equals(TicimaxGetOrderByOrderIdTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxOrderQuery>(payload) ?? new TicimaxOrderQuery();
            if (query.OrderId is null or <= 0)
                return MarketplaceToolResult.Fail("ticimax", TicimaxGetOrderByOrderIdTool, "orderId zorunludur.");

            var order = await _ticimaxService.GetOrderByOrderIdAsync(companyId, query.OrderId.Value, cancellationToken);
            return MarketplaceToolResult.Ok(
                "ticimax",
                TicimaxGetOrderByOrderIdTool,
                JsonSerializer.Serialize(order),
                order is null ? 0 : 1);
        }

        if (toolName.Equals(TicimaxGetOrderByOrderNumberTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxOrderQuery>(payload) ?? new TicimaxOrderQuery();
            if (string.IsNullOrWhiteSpace(query.OrderNumber))
                return MarketplaceToolResult.Fail("ticimax", TicimaxGetOrderByOrderNumberTool, "orderNumber zorunludur.");

            var order = await _ticimaxService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken);
            return MarketplaceToolResult.Ok(
                "ticimax",
                TicimaxGetOrderByOrderNumberTool,
                JsonSerializer.Serialize(order),
                order is null ? 0 : 1);
        }

        if (toolName.Equals(IdeasoftGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IdeasoftOrderQuery>(payload) ?? new IdeasoftOrderQuery();
            return await _ideasoftService.GetOrdersAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(IkasGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IkasOrderQuery>(payload) ?? new IkasOrderQuery();
            if (string.IsNullOrWhiteSpace(query.OrderNumber))
                return MarketplaceToolResult.Fail("ikas", IkasGetOrdersTool, "ikas_get_orders için orderNumber zorunludur.");

            var result = await _ikasService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken);
            return MarketplaceToolResult.Ok(
                "ikas",
                IkasGetOrdersTool,
                JsonSerializer.Serialize(result),
                result.Count);
        }

        if (toolName.Equals(ShopifyGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ShopifyOrderQuery>(payload) ?? new ShopifyOrderQuery();
            if (string.IsNullOrWhiteSpace(query.OrderId))
                return MarketplaceToolResult.Fail("shopify", ShopifyGetOrdersTool, "orderId zorunludur.");

            var order = await _shopifyService.GetOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok(
                "shopify",
                ShopifyGetOrdersTool,
                JsonSerializer.Serialize(order),
                order is null ? 0 : 1);
        }

        if (toolName.Equals(HepsiburadaGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaOrderQuery>(payload) ?? new HepsiburadaOrderQuery();
            if (string.IsNullOrWhiteSpace(query.OrderNumber) && string.IsNullOrWhiteSpace(query.PackageNumber))
                return MarketplaceToolResult.Fail("hepsiburada", HepsiburadaGetOrdersTool, "orderNumber veya packageNumber zorunludur.");

            var result = await _hepsiburadaService.GetOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok(
                "hepsiburada",
                HepsiburadaGetOrdersTool,
                JsonSerializer.Serialize(result),
                result?.Items.Count ?? 0);
        }

        if (toolName.Equals(MngGetPackageStatusTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<MngPackageStatusQuery>(payload) ?? new MngPackageStatusQuery();
                var result = await _mngCargoService.GetPackageStatusAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("mngcargo", MngGetPackageStatusTool, JsonSerializer.Serialize(result), result.Statuses?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("mngcargo", MngGetPackageStatusTool, ex.Message);
            }
        }

        if (toolName.Equals(HepsijetGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<HepsijetTrackingQuery>(payload) ?? new HepsijetTrackingQuery();
                var result = await _hepsijetCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("hepsijetcargo", HepsijetGetTrackingTool, JsonSerializer.Serialize(result), result.Data?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("hepsijetcargo", HepsijetGetTrackingTool, ex.Message);
            }
        }

        if (toolName.Equals(YurticiGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<YurticiTrackingQuery>(payload) ?? new YurticiTrackingQuery();
                var result = await _yurticiCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("yurticicargo", YurticiGetTrackingTool, JsonSerializer.Serialize(result), result.ShippingDeliveryVO?.ShippingDeliveryDetailVO?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("yurticicargo", YurticiGetTrackingTool, ex.Message);
            }
        }

        if (toolName.Equals(ArasGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<ArasTrackingQuery>(payload) ?? new ArasTrackingQuery();
                var result = await _arasCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("arascargo", ArasGetTrackingTool, JsonSerializer.Serialize(result), 1);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("arascargo", ArasGetTrackingTool, ex.Message);
            }
        }

        if (toolName.Equals(SuratGetTrackingTool, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var query = DeserializeOrDefault<SuratTrackingQuery>(payload) ?? new SuratTrackingQuery();
                var result = await _suratCargoService.GetTrackingAsync(companyId, query, cancellationToken);
                return MarketplaceToolResult.Ok("suratcargo", SuratGetTrackingTool, JsonSerializer.Serialize(result), result.Gonderiler?.Count);
            }
            catch (Exception ex)
            {
                return MarketplaceToolResult.Fail("suratcargo", SuratGetTrackingTool, ex.Message);
            }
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

    private static OpenAiTool BuildTicimaxOrderByOrderIdTool()
        => new()
        {
            Type = "function",
            Name = TicimaxGetOrderByOrderIdTool,
            Description = "Ticimax'ta sipariş ID ile tek sipariş çeker. Gerekli ayarlar: siteurl, web_service_code.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderId"] = new() { Type = "integer", Description = "Sipariş ID (zorunlu)." }
                },
                Required = ["orderId"]
            }
        };

    private static OpenAiTool BuildShopifyOrdersTool()
        => new()
        {
            Type = "function",
            Name = ShopifyGetOrdersTool,
            Description = "Shopify'da orderId ile tek sipariş çeker (select). Gerekli ayarlar: shop, access_token, api_version.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderId"] = new() { Type = "string", Description = "Shopify GraphQL Order ID (zorunlu). Örn: gid://shopify/Order/123456789" }
                },
                Required = ["orderId"]
            }
        };

    private static OpenAiTool BuildIdeasoftOrdersTool()
        => new()
        {
            Type = "function",
            Name = IdeasoftGetOrdersTool,
            Description = "Ideasoft siparişlerini çeker (select). Gerekli ayarlar: siteurl, access_token.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["status"] = new() { Type = "string", Description = "Sipariş durumu (opsiyonel)." },
                    ["paymentStatus"] = new() { Type = "string", Description = "Ödeme durumu (opsiyonel). Varsayılan success." },
                    ["startCreatedAt"] = new() { Type = "string", Format = "date-time", Description = "Oluşturulma başlangıç tarihi (opsiyonel)." },
                    ["endCreatedAt"] = new() { Type = "string", Format = "date-time", Description = "Oluşturulma bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 100." }
                }
            }
        };

    private static OpenAiTool BuildBeymenOrdersTool()
        => new()
        {
            Type = "function",
            Name = BeymenGetOrdersTool,
            Description = "Beymen siparişlerini çeker (select). Gerekli ayarlar: api_key (client_id), api_secret (client_secret), siteurl (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["shipmentStatus"] = new() { Type = "string", Description = "Gönderi durumu (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 100." }
                }
            }
        };

    private static OpenAiTool BuildBoynerOrdersTool()
        => new()
        {
            Type = "function",
            Name = BoynerGetOrdersTool,
            Description = "Boyner siparişlerini çeker (select). Gerekli ayarlar: seller_id, client_id/client_secret (veya api_key/api_secret), user_agent (opsiyonel), base_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["status"] = new() { Type = "string", Description = "Paket durumu (opsiyonel). Örn: Created, Picking, Shipped." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                }
            }
        };

    private static OpenAiTool BuildTicimaxOrderByOrderNumberTool()
        => new()
        {
            Type = "function",
            Name = TicimaxGetOrderByOrderNumberTool,
            Description = "Ticimax'ta sipariş numarası ile tek sipariş çeker. Gerekli ayarlar: siteurl, web_service_code.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." }
                },
                Required = ["orderNumber"]
            }
        };

    private static OpenAiTool BuildTrendyolOrdersByDateTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrdersByDateTool,
            Description = "Trendyol siparişlerini tarih aralığına göre çeker. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (zorunlu)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (zorunlu)." },
                    ["status"] = new() { Type = "string", Description = "Sipariş durumu (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50." }
                },
                Required = ["startDate", "endDate"]
            }
        };

    private static OpenAiTool BuildTrendyolOrderByOrderNumberTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrderByOrderNumberTool,
            Description = "Trendyol'da sipariş numarasına göre sipariş çeker. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." }
                },
                Required = ["orderNumber"]
            }
        };

    private static OpenAiTool BuildTrendyolOrderByPackageNumberTool()
        => new()
        {
            Type = "function",
            Name = TrendyolGetOrderByPackageNumberTool,
            Description = "Trendyol'da paket numarasına göre sipariş/paket çeker. Gerekli ayarlar: api_key, api_secret, seller_id.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası (zorunlu)." }
                },
                Required = ["packageNumber"]
            }
        };

    private static OpenAiTool BuildIkasOrdersTool()
        => new()
        {
            Type = "function",
            Name = IkasGetOrdersTool,
            Description = "İkas siparişlerini çeker (select). Gerekli ayarlar: store_name, api_key, api_secret. Opsiyonel: api_version.",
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
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası. orderNumber veya packageNumber alanlarından en az biri zorunludur." },
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası. orderNumber veya packageNumber alanlarından en az biri zorunludur." }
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

    private static OpenAiTool BuildArasTrackingTool()
        => new()
        {
            Type = "function",
            Name = ArasGetTrackingTool,
            Description = "Aras Kargo gönderi takip bilgisini çeker. Gerekli ayarlar: username, password, customer_code, ws_url (opsiyonel).",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["trackingNumber"] = new() { Type = "string", Description = "Aras takip numarası (opsiyonel, öncelikli)." },
                    ["integrationCode"] = new() { Type = "string", Description = "Aras entegrasyon kodu (opsiyonel)." }
                }
            }
        };

    private static OpenAiTool BuildSuratTrackingTool()
        => new()
        {
            Type = "function",
            Name = SuratGetTrackingTool,
            Description = "Sürat Kargo gönderi takip bilgisini referenceId (WebSiparisKodu) ile çeker. Gerekli ayarlar: username, password.",
            Parameters = new OpenAiFunctionParameters
            {
                Type = "object",
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["referenceId"] = new() { Type = "string", Description = "Sürat takipte kullanılacak referenceId/WebSiparisKodu (zorunlu)." }
                },
                Required = ["referenceId"]
            }
        };
}
