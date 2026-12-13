using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>
/// Widget'ın bağlı olduğu eklentinin koduna göre sipariş uyarlayıcısını seçer (şimdilik yalnız Ticimax). Uyarlayıcısı olmayan
/// platformda (ikas) asistan ürün danışmanıdır: sepet ve sipariş sunulmaz.
/// </summary>
public sealed class StorefrontOrderGatewayResolver(
    IStorefrontReferenceRepository referenceRepository,
    IEnumerable<IStorefrontOrderGateway> gateways)
{
    public async Task<IStorefrontOrderGateway> ResolveAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var code = await referenceRepository.GetExtensionCodeAsync(companyExtensionId, cancellationToken) ?? string.Empty;
        return Find(code) ?? throw StorefrontErrors.OrderGatewayNotSupported(code);
    }

    /// <summary>Eklentinin sipariş uyarlayıcısı; platforma sipariş yazılamıyorsa null.</summary>
    public async Task<IStorefrontOrderGateway?> FindAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => await referenceRepository.GetExtensionCodeAsync(companyExtensionId, cancellationToken) is { } code ? Find(code) : null;

    /// <summary>Bu platformda sohbetten sipariş alınabiliyor mu.</summary>
    public bool CanOrder(string providerCode) => Find(providerCode) is not null;

    private IStorefrontOrderGateway? Find(string code)
        => gateways.FirstOrDefault(g => string.Equals(g.ProviderCode, code, StringComparison.OrdinalIgnoreCase));
}
