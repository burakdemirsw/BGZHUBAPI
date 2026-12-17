using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontPaymentMethodService(
    IStorefrontRepository<StorefrontPaymentMethod> methodRepository,
    IStorefrontRepository<StorefrontPaymentMethodMapping> mappingRepository,
    StorefrontOrderGatewayResolver gatewayResolver) : IStorefrontPaymentMethodService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontPaymentMethodOption>> GetAvailableAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
    {
        // Sipariş alınamayan platformda ödeme yöntemi de sunulmaz.
        if (await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not { } gateway)
            return [];

        var (methods, mappings) = await ReadAsync(widget.CompanyId, widget.CompanyExtensionId, cancellationToken);
        return methods
            .Select(m => (Method: m, Mapping: mappings.GetValueOrDefault(m.Code)))
            .Where(m => StorefrontPaymentRules.IsEnabled(m.Method.Code, m.Mapping, gateway))
            .Select(m => ToOption(m.Method, m.Mapping, gateway))
            .OfType<StorefrontPaymentMethodOption>()
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontGatewayPaymentMethod>> GetEnabledAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        if (await gatewayResolver.FindAsync(companyExtensionId, cancellationToken) is not { } gateway)
            return [];

        var (methods, mappings) = await ReadAsync(companyId, companyExtensionId, cancellationToken);
        return methods
            .Where(m => !StorefrontPaymentRules.IsSiteCheckout(m.Code)
                && StorefrontPaymentRules.IsEnabled(m.Code, mappings.GetValueOrDefault(m.Code), gateway)
                && StorefrontPaymentRules.IsSupported(gateway, m.Code))
            .Select(m => new StorefrontGatewayPaymentMethod(m.Code, m.Description))
            .ToList();
    }

    /// <summary>Aktif ortak yöntemler (sırasıyla) ve sitedeki karşılıkları.</summary>
    private async Task<(List<StorefrontPaymentMethod> Methods, Dictionary<string, StorefrontPaymentMethodMapping> Mappings)> ReadAsync(
        Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken)
    {
        var methods = await methodRepository
            .GetWhere(m => m.IsActive, tracking: false)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(cancellationToken);
        var mappings = await mappingRepository
            .GetWhere(m => m.CompanyId == companyId && m.CompanyExtensionId == companyExtensionId, tracking: false)
            .ToDictionaryAsync(m => m.PaymentMethodCode, cancellationToken);
        return (methods, mappings);
    }

    /// <summary>Eşleme yoksa (ya da tipi girilmemişse) platformun varsayılan ödeme tipi; platform yöntemi tanımıyorsa null.</summary>
    private static StorefrontPaymentMethodOption? ToOption(
        StorefrontPaymentMethod method, StorefrontPaymentMethodMapping? mapping, IStorefrontOrderGateway gateway)
    {
        var externalType = StorefrontPaymentRules.ExternalType(gateway, method.Code, mapping);
        return externalType is null
            ? null
            : new StorefrontPaymentMethodOption(
                method.Code,
                StorefrontPaymentRules.Name(method, gateway),
                method.IsCashOnDelivery,
                externalType.Value,
                mapping?.ExternalPaymentOptionId,
                mapping?.ExternalBankAccountId,
                method.IsCashOnDelivery ? mapping?.MaxOrderAmount : null,
                method.IsCashOnDelivery ? StorefrontCashOnDeliveryRules.ReadTiers(mapping) : []);
    }
}
