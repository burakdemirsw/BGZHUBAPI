using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontPaymentMethodService(
    IStorefrontRepository<StorefrontPaymentMethod> methodRepository,
    IStorefrontRepository<StorefrontPaymentMethodMapping> mappingRepository,
    IStorefrontRepository<StorefrontPaymentAccount> accountRepository,
    StorefrontOrderGatewayResolver gatewayResolver,
    IOptions<StorefrontChatOptions> options) : IStorefrontPaymentMethodService
{
    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontPaymentMethodOption>> GetAvailableAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? currencyCode = null, CancellationToken cancellationToken = default)
    {
        // Sipariş alınamayan platformda ödeme yöntemi de sunulmaz.
        if (await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not { } gateway)
            return [];

        var (methods, mappings) = await ReadAsync(widget.CompanyId, widget.CompanyExtensionId, cancellationToken);

        var available = new List<StorefrontPaymentMethodOption>();
        foreach (var method in methods)
        {
            mappings.TryGetValue(method.Code, out var mapping);
            if (!StorefrontPaymentRules.IsEnabled(method.Code, mapping) || !StorefrontPaymentRules.SupportsCurrency(method.Code, currencyCode))
                continue;
            if (ToOption(method, mapping, gateway) is not { } option)
                continue;
            if (StorefrontPaymentRules.RequiresAccount(method.Code) && !await IsAccountUsableAsync(session, cancellationToken))
                continue;

            available.Add(option);
        }

        return available;
    }

    /// <inheritdoc />
    public async Task<StorefrontPaymentMethodOption?> GetOptionAsync(StorefrontWidget widget, string code, CancellationToken cancellationToken = default)
    {
        if (await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is not { } gateway)
            return null;

        var method = await methodRepository.GetWhere(m => m.Code == code, tracking: false).FirstOrDefaultAsync(cancellationToken);
        if (method is null)
            return null;

        var mapping = await mappingRepository
            .GetWhere(m => m.CompanyId == widget.CompanyId && m.CompanyExtensionId == widget.CompanyExtensionId && m.PaymentMethodCode == code, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        return ToOption(method, mapping, gateway);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontGatewayPaymentMethod>> GetEnabledAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        if (await gatewayResolver.FindAsync(companyExtensionId, cancellationToken) is not { } gateway)
            return [];

        var (methods, mappings) = await ReadAsync(companyId, companyExtensionId, cancellationToken);
        return methods
            .Where(m => StorefrontPaymentRules.IsEnabled(m.Code, mappings.GetValueOrDefault(m.Code)) && StorefrontPaymentRules.IsSupported(gateway, m.Code))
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

    /// <summary>
    /// Mağazanın PayTR hesabı kayıtlı ve bu sohbette kullanılabilir mi. Deneme modunda yalnız panelden açılan deneme
    /// sohbetinde: sitedeki ziyaretçi para ödemeden sipariş veremez.
    /// </summary>
    private async Task<bool> IsAccountUsableAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var isTestMode = await accountRepository
            .GetWhere(a => a.CompanyId == session.CompanyId && a.ProviderCode == StorefrontCodes.PaymentProviders.PayTr, tracking: false)
            .Select(a => (bool?)a.IsTestMode)
            .FirstOrDefaultAsync(cancellationToken);
        return isTestMode is { } isTest && (!isTest || StorefrontDomainRules.IsPanelOrigin(session.Origin, _options.PanelOrigins));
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
                method.Description,
                method.IsCashOnDelivery,
                externalType.Value,
                mapping?.ExternalPaymentOptionId,
                mapping?.ExternalBankAccountId,
                method.IsCashOnDelivery ? mapping?.MaxOrderAmount : null,
                method.IsCashOnDelivery ? StorefrontCashOnDeliveryRules.ReadTiers(mapping) : []);
    }
}
