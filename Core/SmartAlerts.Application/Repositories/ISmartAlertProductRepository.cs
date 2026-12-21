using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Application.Repositories;

/// <summary>Sitelerin bilinen stok ve fiyatları (dbo.SmartAlertProducts, varyasyonlar dbo.SmartAlertProductVariants).</summary>
public interface ISmartAlertProductRepository
{
    /// <summary>Sitenin verilen ürünleri, sitedeki kimliğe göre; değişiklikler <see cref="SaveAsync"/> ile yazılır.</summary>
    Task<Dictionary<string, SmartAlertProduct>> GetForUpdateAsync(Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sitenin verilen varyasyonları ve ürünleri, sitedeki varyasyon numarasına göre (siparişin satırı varyantı gösteren site,
    /// Shopify); siteden kalkanlar da gelir, henüz okunmamış varyasyon gelmez.
    /// </summary>
    Task<Dictionary<string, SmartAlertVariantRef>> GetByExternalVariantIdsAsync(
        Guid companyExtensionId, IReadOnlyCollection<string> externalVariantIds, CancellationToken cancellationToken = default);

    /// <summary>Ürünlerin kayıtlı varyasyonları (siteden kalkanlar dahil), ürüne göre; değişiklikler <see cref="SaveAsync"/> ile yazılır.</summary>
    Task<ILookup<Guid, SmartAlertProductVariant>> GetVariantsForUpdateAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    /// <summary>Okunan ürünlerin ve varyasyonların değişikliklerini, yeni ürünleri ve varyasyonları yazar.</summary>
    Task SaveAsync(
        IReadOnlyCollection<SmartAlertProduct> newProducts, IReadOnlyCollection<SmartAlertProductVariant> newVariants, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tam okumada görülmeyen ürünleri (ve varyasyonlarını) sitede yok sayar; yok sayılan ürünlerin ve varyasyonlarının kimliklerini
    /// döner.
    /// </summary>
    Task<(List<Guid> ProductIds, List<Guid> VariantIds)> MarkMissingAsRemovedAsync(
        Guid companyExtensionId, IReadOnlySet<string> seenExternalIds, CancellationToken cancellationToken = default);

    /// <summary>Verilen sitelerdeki ürünlerin sayfası, ada göre; sitede satışta olanlar önce, siteden kalkanlar gelmez.</summary>
    /// <param name="words">Her biri ürünün adında, stok kodunda ya da barkodunda geçmelidir; boşsa hepsi.</param>
    Task<(List<SmartAlertProductSummary> Items, int TotalCount)> GetPagedAsync(
        IReadOnlyCollection<Guid> companyExtensionIds, IReadOnlyCollection<string> words, int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Şirketin verilen ürünleri, ada göre; siteden kalkanlar da gelir, başka şirketin ürünü gelmez.</summary>
    Task<List<SmartAlertProductSummary>> GetSummariesAsync(Guid companyId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    /// <summary>Şirketin verilen varyasyonları; siteden kalkanlar da gelir, başka şirketinki gelmez.</summary>
    Task<List<SmartAlertProductVariantSummary>> GetVariantSummariesAsync(
        Guid companyId, IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken = default);

    /// <summary>Ürünlerin sitede duran varyasyonları, sitedeki sırayla (ürünler çağıranın şirketinden gelmelidir).</summary>
    Task<List<SmartAlertProductVariantSummary>> GetVariantsOfAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    /// <summary>Sitenin ürünleri var ama hiçbirinin varyasyonu okunmamış mı.</summary>
    Task<bool> HasProductsWithoutVariantsAsync(Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin sitelerindeki ürün sayısı (siteden kalkanlar hariç), siteye göre.</summary>
    Task<Dictionary<Guid, int>> CountBySiteAsync(Guid companyId, CancellationToken cancellationToken = default);
}
