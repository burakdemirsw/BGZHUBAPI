using System;
using System.Linq;
using System.Linq.Expressions;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Ürün görseli taramasının ve aramasının ortak kuralları.</summary>
internal static class StorefrontImageRules
{
    /// <summary>Okunamayan görsel bu kadar denemeden sonra bırakılır (ürünün görsel adresi değişirse yeniden taranır).</summary>
    public const int MaxAttempts = 6;

    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Görselleri taranan ürün: satışta ve en az bir varyantı stokta (kritik stok düşülmeden; stoğu bitince de satılan varyant
    /// stokta sayılır, <see cref="StorefrontCatalogMapper.InStock"/>). Stokta olmayan ürünün görseli Qdrant'ta yer tutmasın diye
    /// taranmaz, taranmışın vektörü silinir; ürün stoğa girince yeniden taranır (kullanıcı kararı, 2026-12-22). Firma
    /// asistan ayarında stoksuzları da açtıysa (<see cref="StorefrontWidget.IsOutOfStockImageSearchEnabled"/>) satıştaki bütün
    /// ürünler taranır. <paramref name="widgets"/> aynı sorgunun bağlamındaki asistan ayarlarıdır.
    /// </summary>
    public static Expression<Func<StorefrontCatalogProduct, bool>> IsScannedProduct(IQueryable<StorefrontWidget> widgets)
        => p => p.IsActive
            && ((p.MaxVariantStock ?? p.TotalStock) > 0
                || widgets.Any(w => w.CompanyExtensionId == p.CompanyExtensionId && w.IsOutOfStockImageSearchEnabled));

    /// <summary>Sonraki deneme: 30 dk, 1 sa, 2 sa, 4 sa… sonra.</summary>
    public static DateTime NextAttempt(int attemptCount, DateTime now)
        => now + FirstRetryDelay * Math.Pow(2, Math.Clamp(attemptCount - 1, 0, MaxAttempts));

    /// <summary>
    /// Eklentinin vektör koleksiyonu. Model adı da koleksiyonun adındadır: farklı modellerin vektörleri karşılaştırılamaz.
    /// </summary>
    public static string CollectionName(Guid companyExtensionId, string modelVersion)
        => $"storefront_{companyExtensionId:N}_{modelVersion}";
}
