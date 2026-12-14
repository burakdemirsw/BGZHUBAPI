using System;
using System.Collections.Generic;
using System.Linq;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Checkout;

namespace Storefront.Persistance.Concretes.Services;

/// <summary>
/// E-ticaret sitesinde asistanın neleri yapabildiği: platformun uyarlayıcılarından okunur. Panel yapamadığı ayarı açtırmaz, hangi
/// platformda çalıştığını yazar. Platforma yeni uyarlayıcı eklenince ayarı kendiliğinden açılır.
/// </summary>
public sealed class StorefrontSourceFeatures(
    StorefrontOrderGatewayResolver gatewayResolver,
    IEnumerable<IStorefrontCouponReader> couponReaders,
    IEnumerable<IStorefrontOrderHistoryReader> historyReaders)
{
    /// <summary>Şirketin bağlı sitesi.</summary>
    public StorefrontSourceOptionResponse Describe(StorefrontSourceOptionResponse source)
    {
        var gateway = gatewayResolver.Find(source.Code);
        var platform = DescribePlatform(source.Code, gateway);
        return source with
        {
            CanOrder = platform.CanOrder,
            DefaultOrderSource = gateway?.DefaultOrderSource,
            IsOrderEnabledByDefault = gateway is { IsEnabledByDefault: true },
            UsesPlatformCodes = platform.UsesPlatformCodes,
            CanCancelOrder = platform.CanCancelOrder,
            CanGiveCoupon = platform.CanGiveCoupon,
            CanPairProducts = platform.CanPairProducts,
        };
    }

    /// <summary>Asistanın bağlanabildiği bütün platformlar; şirkette bağlı olması gerekmez.</summary>
    public IReadOnlyList<StorefrontPlatformResponse> DescribePlatforms()
        => StorefrontCodes.SourceProviders.Supported.Select(code => DescribePlatform(code, gatewayResolver.Find(code))).ToList();

    /// <summary>Kupon ve "birlikte alınanlar" sohbetteki sepete bağlıdır; sipariş alınamayan platformda okuyucusu olsa da çalışmaz.</summary>
    private StorefrontPlatformResponse DescribePlatform(string code, IStorefrontOrderGateway? gateway) => new(
        code,
        StorefrontCodes.SourceProviders.NameOf(code),
        CanOrder: gateway is not null,
        NeedsOrderSetup: gateway is { IsEnabledByDefault: false },
        UsesPlatformCodes: gateway is { UsesPlatformCodes: true },
        CanCancelOrder: gateway is IStorefrontOrderCancelGateway,
        CanGiveCoupon: gateway is not null && couponReaders.Any(r => IsSame(r.ProviderCode, code)),
        CanPairProducts: gateway is not null && historyReaders.Any(r => IsSame(r.ProviderCode, code)),
        CanPayByCard: gateway is { SupportsSiteCheckout: true },
        CanReadMemberOrders: gateway is { CanReadMemberOrders: true },
        CanNameOrderSource: gateway is { AcceptsNewOrderSource: true },
        HasSizeFinder: StorefrontCodes.SourceProviders.WithSizeFinder.Contains(code, StringComparer.OrdinalIgnoreCase));

    private static bool IsSame(string providerCode, string code) => string.Equals(providerCode, code, StringComparison.OrdinalIgnoreCase);
}
