using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebi açılamayan ürünler (<c>dbo.WmsReturnClaimExcludedProducts</c>). İkisi de boşsa her ürün iade edilebilir.
/// </summary>
/// <param name="Codes">Stok kodu ya da barkod; siparişteki ürünün kodu birebir aynıysa (büyük / küçük harf fark etmez).</param>
/// <param name="Keywords">Ürün adında geçen kelime, örn. "iç giyim".</param>
public sealed record WmsReturnClaimExcludedProductsDto(IReadOnlyList<string> Codes, IReadOnlyList<string> Keywords)
{
    public static WmsReturnClaimExcludedProductsDto Empty { get; } = new([], []);
}

/// <summary>
/// Siparişteki ürünün iade talebine kapalı olup olmadığını söyler: stok kodu ya da barkodu listedeki bir koda eşitse ya da
/// adında listedeki bir kelime geçiyorsa. Kelime Türkçe kurallarla aranır ("KÜPELİ" içinde "küpeli" bulunur).
/// </summary>
public sealed class OrderReturnExclusion
{
    private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    private readonly HashSet<string> _codes;
    private readonly string[] _keywords;

    public OrderReturnExclusion(WmsReturnClaimExcludedProductsDto products)
    {
        ArgumentNullException.ThrowIfNull(products);
        _codes = new HashSet<string>(
            products.Codes.Select(c => c.Trim()).Where(c => c.Length > 0),
            StringComparer.OrdinalIgnoreCase);
        _keywords = products.Keywords.Select(k => k.Trim()).Where(k => k.Length > 0).ToArray();
    }

    public bool IsEmpty => _codes.Count == 0 && _keywords.Length == 0;

    public bool IsExcluded(string? stockCode, string? barcode, string? productName) =>
        IsCode(stockCode) || IsCode(barcode) || HasKeyword(productName);

    private bool IsCode(string? code) =>
        !string.IsNullOrWhiteSpace(code) && _codes.Contains(code.Trim());

    private bool HasKeyword(string? productName) =>
        !string.IsNullOrWhiteSpace(productName)
        && _keywords.Any(keyword => Turkish.IndexOf(productName, keyword, CompareOptions.IgnoreCase) >= 0);
}
