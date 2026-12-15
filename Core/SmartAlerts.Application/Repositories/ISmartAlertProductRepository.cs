using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Application.Repositories;

/// <summary>Sitelerin bilinen stok ve fiyatları (dbo.SmartAlertProducts).</summary>
public interface ISmartAlertProductRepository
{
    /// <summary>Sitenin verilen ürünleri, sitedeki kimliğe göre; değişiklikler <see cref="SaveAsync"/> ile yazılır.</summary>
    Task<Dictionary<string, SmartAlertProduct>> GetForUpdateAsync(Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, CancellationToken cancellationToken = default);

    /// <summary>Okunan ürünlerin değişikliklerini ve yeni ürünleri yazar.</summary>
    Task SaveAsync(IReadOnlyCollection<SmartAlertProduct> newProducts, CancellationToken cancellationToken = default);

    /// <summary>Tam okumada görülmeyen ürünleri sitede yok sayar; yok sayılan ürünlerin kimliklerini döner.</summary>
    Task<List<Guid>> MarkMissingAsRemovedAsync(Guid companyExtensionId, IReadOnlySet<string> seenExternalIds, CancellationToken cancellationToken = default);

    /// <summary>Verilen sitelerdeki ürünlerin sayfası, ada göre; sitede satışta olanlar önce, siteden kalkanlar gelmez.</summary>
    /// <param name="words">Her biri ürünün adında, stok kodunda ya da barkodunda geçmelidir; boşsa hepsi.</param>
    Task<(List<SmartAlertProductSummary> Items, int TotalCount)> GetPagedAsync(
        IReadOnlyCollection<Guid> companyExtensionIds, IReadOnlyCollection<string> words, int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Şirketin verilen ürünleri, ada göre; siteden kalkanlar da gelir, başka şirketin ürünü gelmez.</summary>
    Task<List<SmartAlertProductSummary>> GetSummariesAsync(Guid companyId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);

    /// <summary>Şirketin sitelerindeki ürün sayısı (siteden kalkanlar hariç), siteye göre.</summary>
    Task<Dictionary<Guid, int>> CountBySiteAsync(Guid companyId, CancellationToken cancellationToken = default);
}
