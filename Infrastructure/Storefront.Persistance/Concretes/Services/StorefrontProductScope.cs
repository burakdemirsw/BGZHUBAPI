using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services;

/// <summary>
/// Asistan bu sitede ürün gösterebiliyor mu: site ürün satıyor (çalışma şekli) ve ürünleri okunabiliyor. Gösteremiyorsa ürün araçları,
/// sepet, beden önerisi, stok / fiyat haberi ve sipariş durumu sunulmaz; bu özelliklerin kayıtlı ayarı silinmez.
/// </summary>
public sealed class StorefrontProductScope(IStorefrontReferenceRepository referenceRepository)
{
    public async Task<bool> HasProductsAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
        => widget.AssistantMode == StorefrontCodes.AssistantModes.Sales
            && await referenceRepository.GetExtensionCodeAsync(widget.CompanyExtensionId, cancellationToken) is { } code
            && StorefrontSourceFeatures.HasCatalog(code);
}
