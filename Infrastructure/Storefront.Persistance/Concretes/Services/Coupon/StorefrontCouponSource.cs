using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Coupon;

/// <summary>Kuponu bağlı olduğu siteden okur: platformun okuyucusunu seçer ve cevabı sınırlı süre bekler.</summary>
public sealed class StorefrontCouponSource(
    IStorefrontReferenceRepository referenceRepository,
    IEnumerable<IStorefrontCouponReader> readers,
    IMemoryCache cache)
{
    /// <summary>Ziyaretçi sepete ekleme cevabını bekler; site yavaşsa kupondan vazgeçilir.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    /// <summary>Eklentinin kuponları okunabiliyor mu.</summary>
    public async Task<bool> IsSupportedAsync(Guid companyExtensionId, CancellationToken cancellationToken)
        => await FindReaderAsync(companyExtensionId, cancellationToken) is not null;

    /// <summary>Kuponun güncel hâli; kupon yoksa ya da platform desteklenmiyorsa null. Siteye ulaşılamazsa istisna fırlatır.</summary>
    public async Task<StorefrontSiteCoupon?> FindAsync(Guid companyId, Guid companyExtensionId, string code, CancellationToken cancellationToken)
        => await FindReaderAsync(companyExtensionId, cancellationToken) is { } reader
            ? await reader.FindAsync(companyId, code, cancellationToken).WaitAsync(Timeout, cancellationToken)
            : null;

    /// <summary>
    /// Kupon verilirken bakılan hâli (en çok 5 dk eski): süresi dolmuş kupon yüzünden her sepet işleminde site okunmasın.
    /// Siparişteki indirim <see cref="FindAsync"/> ile canlı okunur.
    /// </summary>
    public async Task<StorefrontSiteCoupon?> FindCachedAsync(Guid companyId, Guid companyExtensionId, string code, CancellationToken cancellationToken)
    {
        var key = $"storefront-coupon:{companyExtensionId:N}:{code}";
        if (cache.TryGetValue(key, out StorefrontSiteCoupon? cached))
            return cached;

        var coupon = await FindAsync(companyId, companyExtensionId, code, cancellationToken);
        return cache.Set(key, coupon, CacheDuration);
    }

    private async Task<IStorefrontCouponReader?> FindReaderAsync(Guid companyExtensionId, CancellationToken cancellationToken)
        => await referenceRepository.GetExtensionCodeAsync(companyExtensionId, cancellationToken) is { } code
            ? readers.FirstOrDefault(r => string.Equals(r.ProviderCode, code, StringComparison.OrdinalIgnoreCase))
            : null;
}
