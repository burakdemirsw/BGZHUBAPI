using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>Hediye çekinin indirimi: sabit tutar ya da yüzde.</summary>
public enum TicimaxGiftVoucherDiscount
{
    Amount,
    Percent
}

/// <summary>Sitede bir üyeye açılacak hediye çeki. Tarih Türkiye saatidir.</summary>
public sealed record TicimaxGiftVoucherRequest
{
    /// <summary>Çek yalnız bu üyeye geçer; üyesiz çek açılmaz (kodu bilen herkes kullanabilirdi).</summary>
    public required int MemberId { get; init; }

    public string? MemberName { get; init; }

    /// <summary>Kodun başı; ardına 8 haneli rastgele kod eklenir.</summary>
    public required string CodePrefix { get; init; }

    public required TicimaxGiftVoucherDiscount Discount { get; init; }

    /// <summary>İndirim tutarı ya da yüzdesi.</summary>
    public required decimal Value { get; init; }

    /// <summary>Çekin geçeceği en az ürün tutarı; 0: sınır yok.</summary>
    public decimal MinimumAmount { get; init; }

    /// <summary>Çekin geçtiği son gün (gün sonuna kadar).</summary>
    public required DateTime ValidUntil { get; init; }

    public int UsageCount { get; init; } = 1;

    public bool AllowDiscountedProducts { get; init; } = true;

    /// <summary>Sitedeki başka kampanyalarla birlikte geçer.</summary>
    public bool IsCombinable { get; init; } = true;

    public bool HasFreeShipping { get; init; }

    /// <summary>Yalnız bu kategorideki ürünlerde geçer; 0: bütün kategoriler.</summary>
    public int CategoryId { get; init; }

    /// <summary>Yalnız bu markanın ürünlerinde geçer; 0: bütün markalar.</summary>
    public int BrandId { get; init; }

    public bool IsWebActive { get; init; } = true;

    public bool IsMobileActive { get; init; } = true;

    public bool IsAndroidActive { get; init; } = true;

    public bool IsIosActive { get; init; } = true;
}

/// <summary>Sitedeki kategori; <see cref="ParentId"/> en üstteki kategoride 0'dır.</summary>
public sealed record TicimaxCategory(int Id, int ParentId, string Name, bool IsActive);

/// <summary>Sitedeki marka.</summary>
public sealed record TicimaxBrand(int Id, string Name, bool IsActive);
