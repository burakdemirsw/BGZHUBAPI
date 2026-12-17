using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// ikas'ta tek müşteriye kupon açar (izin: kampanya düzenleme). ikas'ta kuponun indirimi ve tarihi kampanyadadır: aynı gün aynı
/// ayarla açılan kuponlar mağazanın paneli dolmasın diye tek kampanyada toplanır.
/// </summary>
public interface IIkasCouponService
{
    /// <summary>Kuponun kodunu döner; indirimi istendiği gibi görünmeyen kampanyanın kodu dönmez.</summary>
    Task<string> IssueAsync(Guid companyId, CustomerCouponRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CustomerCouponScope>> GetCategoriesAsync(Guid companyId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CustomerCouponScope>> GetBrandsAsync(Guid companyId, CancellationToken cancellationToken = default);
}
