using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Application.Repositories;

/// <summary>Sitelerin son okunan stok ve fiyatları (dbo.SmartAlertProducts).</summary>
public interface ISmartAlertProductRepository
{
    /// <summary>Sitenin verilen ürünleri, sitedeki kimliğe göre; değişiklikler <see cref="SavePageAsync"/> ile yazılır.</summary>
    Task<Dictionary<string, SmartAlertProduct>> GetForUpdateAsync(Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, CancellationToken cancellationToken = default);

    /// <summary>Sayfanın değişikliklerini ve yeni ürünlerini yazar.</summary>
    Task SavePageAsync(IReadOnlyCollection<SmartAlertProduct> newProducts, CancellationToken cancellationToken = default);

    /// <summary>Tam taramada görülmeyen ürünleri sitede yok sayar.</summary>
    Task MarkMissingAsRemovedAsync(Guid companyExtensionId, IReadOnlySet<string> seenExternalIds, CancellationToken cancellationToken = default);

    /// <summary>Sitenin ürünlerinin kimlikleri (sitedeki kimlik → kayıt kimliği).</summary>
    Task<Dictionary<string, Guid>> GetIdsAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Verilen ürünler, kimliğe göre; siteden kalkan ürünler gelmez.</summary>
    Task<Dictionary<Guid, SmartAlertProduct>> GetByIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    /// <summary>Verilen andan sonra fiyatı düşmüş ve hâlâ düşük olan, satıştaki ürünler.</summary>
    Task<List<SmartAlertProduct>> GetCheapenedAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default);
}
