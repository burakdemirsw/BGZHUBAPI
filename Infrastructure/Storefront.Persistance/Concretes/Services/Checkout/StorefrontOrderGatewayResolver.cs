using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>
/// Widget'ın bağlı olduğu eklentinin koduna göre sipariş uyarlayıcısını seçer. Uyarlayıcısı olmayan platformda ve "Sohbetten
/// sipariş al" kapalıyken asistan ürün danışmanıdır: sepet ve sipariş sunulmaz.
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

    /// <summary>
    /// Widget sohbetten yeni sipariş alıyorsa uyarlayıcısı; mağaza kapattıysa, site ürün satmıyorsa ya da platforma sipariş
    /// yazılamıyorsa null.
    /// </summary>
    public async Task<IStorefrontOrderGateway?> FindForOrderingAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
        => widget is { IsOrderEnabled: true, AssistantMode: StorefrontCodes.AssistantModes.Sales } ? await FindAsync(widget.CompanyExtensionId, cancellationToken) : null;

    /// <summary>
    /// Eklentinin sipariş uyarlayıcısı; platforma sipariş yazılamıyorsa null. Sipariş alma kapatılsa da verilmiş siparişler için
    /// (durum, iptal, havale takibi, ödenmiş siparişin gönderimi) kullanılır.
    /// </summary>
    public async Task<IStorefrontOrderGateway?> FindAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => await referenceRepository.GetExtensionCodeAsync(companyExtensionId, cancellationToken) is { } code ? Find(code) : null;

    /// <summary>Sağlayıcı kodunun sipariş uyarlayıcısı; platforma sipariş yazılamıyorsa null.</summary>
    public IStorefrontOrderGateway? Find(string code)
        => gateways.FirstOrDefault(g => string.Equals(g.ProviderCode, code, StringComparison.OrdinalIgnoreCase));
}
