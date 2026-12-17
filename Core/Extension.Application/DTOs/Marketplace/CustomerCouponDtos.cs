using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// ikas ya da Shopify'da tek müşteriye açılacak indirim kodu. Sitenin karşılığı olmayan seçenek yok sayılmaz, hiç gönderilmez:
/// hangi seçeneğin hangi sitede bulunduğunu çağıran bilir. Tutarlar TL'dir.
/// </summary>
public sealed record CustomerCouponRequest
{
    /// <summary>Kodun başı; ardına rastgele 8 hane eklenir.</summary>
    public required string CodePrefix { get; init; }

    /// <summary>Kampanyanın mağaza panelinde görünen adının başı.</summary>
    public required string Title { get; init; }

    /// <summary>Sitedeki müşteri kimliği; kodu yalnız o kullanabilir.</summary>
    public required string CustomerId { get; init; }

    public required bool IsPercent { get; init; }

    /// <summary>İndirim yüzdesi ya da tutarı.</summary>
    public required decimal Value { get; init; }

    /// <summary>Kodun geçtiği en az alışveriş tutarı; 0: sınır yok.</summary>
    public decimal MinimumAmount { get; init; }

    /// <summary>Kodun geçtiği son gün (Türkiye günü, dahil).</summary>
    public required DateOnly EndDate { get; init; }

    public int UsageCount { get; init; } = 1;

    /// <summary>Başka kampanyalarla birlikte kullanılabilir.</summary>
    public bool IsCombinable { get; init; }

    /// <summary>İndirimli ürünlerde de geçer (yalnız ikas).</summary>
    public bool AllowDiscountedProducts { get; init; } = true;

    /// <summary>Kargo da ücretsiz olur (yalnız ikas).</summary>
    public bool HasFreeShipping { get; init; }

    /// <summary>ikas'ta kategori, Shopify'da koleksiyon; boşsa bütün ürünler.</summary>
    public string? CategoryId { get; init; }

    /// <summary>Marka (yalnız ikas); boşsa bütün markalar.</summary>
    public string? BrandId { get; init; }
}

/// <summary>Kodun sınırlanabileceği kategori, koleksiyon ya da marka.</summary>
/// <param name="ParentId">Üst kategori; yoksa null.</param>
public sealed record CustomerCouponScope(string Id, string Name, string? ParentId = null);
