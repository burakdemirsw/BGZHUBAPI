using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>Widget'ın bağlı olduğu eklentinin koduna göre sipariş uyarlayıcısını seçer (şimdilik yalnız Ticimax).</summary>
public sealed class StorefrontOrderGatewayResolver(
    IStorefrontReferenceRepository referenceRepository,
    IEnumerable<IStorefrontOrderGateway> gateways)
{
    public async Task<IStorefrontOrderGateway> ResolveAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var code = await referenceRepository.GetExtensionCodeAsync(companyExtensionId, cancellationToken) ?? string.Empty;
        return gateways.FirstOrDefault(g => string.Equals(g.ProviderCode, code, StringComparison.OrdinalIgnoreCase))
            ?? throw StorefrontErrors.OrderGatewayNotSupported(code);
    }
}
