using System;
using System.Collections.Generic;
using System.Linq;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Services.Checkout;

namespace Storefront.Persistance.Concretes.Services;

/// <summary>
/// E-ticaret sitesinde asistanın neleri yapabildiği: platformun uyarlayıcılarından okunur, panel yapamadığı ayarı göstermez.
/// Platforma yeni uyarlayıcı eklenince ayarı kendiliğinden açılır.
/// </summary>
public sealed class StorefrontSourceFeatures(
    StorefrontOrderGatewayResolver gatewayResolver,
    IEnumerable<IStorefrontCouponReader> couponReaders,
    IEnumerable<IStorefrontOrderHistoryReader> historyReaders)
{
    public StorefrontSourceOptionResponse Describe(StorefrontSourceOptionResponse source)
        => gatewayResolver.Find(source.Code) is { } gateway
            ? source with
            {
                CanOrder = true,
                DefaultOrderSource = gateway.DefaultOrderSource,
                IsOrderEnabledByDefault = gateway.IsEnabledByDefault,
                UsesPlatformCodes = gateway.UsesPlatformCodes,
                CanCancelOrder = gateway is IStorefrontOrderCancelGateway,
                CanGiveCoupon = couponReaders.Any(r => IsSame(r.ProviderCode, source.Code)),
                CanPairProducts = historyReaders.Any(r => IsSame(r.ProviderCode, source.Code)),
            }
            : source;

    private static bool IsSame(string providerCode, string code) => string.Equals(providerCode, code, StringComparison.OrdinalIgnoreCase);
}
