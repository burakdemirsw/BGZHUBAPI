using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Company;
using Extension.Application.Services;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services;

/// <summary>
/// "Kendi Sitem": hazır altyapı (Ticimax, ikas, Shopify) kullanmayan site. Bağlantı bilgisi istemediği için müşteri eklenti kurmaz;
/// seçenek her şirkete gösterilir, şirketin eklenti satırı asistan bu siteyle ilk kaydedilirken açılır.
/// </summary>
public sealed class StorefrontOwnSite(
    IStorefrontReferenceRepository referenceRepository, ICompanyExtensionService companyExtensionService)
{
    private const string Code = StorefrontCodes.SourceProviders.OwnSite;

    /// <summary>Şirketin listesinde henüz olmayan seçenek (Id'si boştur); satırı zaten açılmışsa ya da eklenti tanımı kapalıysa null.</summary>
    public async Task<StorefrontSourceOptionResponse?> FindNewOptionAsync(
        IReadOnlyCollection<StorefrontSourceOptionResponse> sources, CancellationToken cancellationToken = default)
        => sources.Any(s => s.Code == Code) || await referenceRepository.FindExtensionDefinitionAsync(Code, cancellationToken) is null
            ? null
            : new StorefrontSourceOptionResponse(Guid.Empty, Code, StorefrontCodes.SourceProviders.NameOf(Code), IsEnabled: true);

    /// <summary>Şirketin "Kendi Sitem" satırı; yoksa açar. AI Sohbet'in eklentilerinde görünmez, sorulacak verisi yoktur.</summary>
    public async Task<Guid> EnsureAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var existing = await referenceRepository.GetSourceExtensionsAsync(companyId, [Code], cancellationToken);
        if (existing.Count > 0)
            return existing[0].CompanyExtensionId;

        var definition = await referenceRepository.FindExtensionDefinitionAsync(Code, cancellationToken) ?? throw StorefrontErrors.OwnSiteUnavailable;
        var created = await companyExtensionService.CreateCompanyExtensionAsync(
            new CreateCompanyExtensionRequest(companyId, definition.Id, IsEnabled: true, Priority: 0, IsChatEnabled: false));
        return created.Id;
    }
}
