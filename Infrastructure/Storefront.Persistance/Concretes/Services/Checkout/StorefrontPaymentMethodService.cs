using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;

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
        var methods = await methodRepository
            .GetWhere(m => m.IsActive, tracking: false)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(cancellationToken);

        var mappings = await mappingRepository
            .GetWhere(m => m.CompanyId == widget.CompanyId && m.CompanyExtensionId == widget.CompanyExtensionId, tracking: false)
            .ToDictionaryAsync(m => m.PaymentMethodCode, cancellationToken);

        var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);

        var options = new List<StorefrontPaymentMethodOption>();
        foreach (var method in methods)
        {
            mappings.TryGetValue(method.Code, out var mapping);
            if (mapping is { IsEnabled: false })
                continue;

            // Eşleme yoksa (ya da tipi girilmemişse) platformun varsayılan ödeme tipi; platform yöntemi tanımıyorsa sunulmaz.
            var externalType = mapping is { ExternalPaymentType: > 0 }
                ? mapping.ExternalPaymentType
                : gateway.GetDefaultPaymentType(method.Code);
            if (externalType is null)
                continue;

            options.Add(new StorefrontPaymentMethodOption(
                method.Code,
                method.Description,
                method.IsCashOnDelivery,
                externalType.Value,
                mapping?.ExternalPaymentOptionId,
                mapping?.ExternalBankAccountId));
        }

        return options;
    }
}
