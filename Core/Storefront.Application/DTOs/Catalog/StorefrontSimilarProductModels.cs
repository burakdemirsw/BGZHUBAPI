using System.Collections.Generic;

namespace Storefront.Application.DTOs.Catalog;

/// <summary>
/// Benzer ürün isteği. Size verilirse yalnız o bedeni stokta olan ürünler döner; Color önce gelecek renktir (verilmezse
/// ürünün kendi rengi).
/// </summary>
public sealed record StorefrontSimilarProductQuery(string ProductId, string? Size = null, string? Color = null);

/// <summary>
/// Benzer ürün, siteden okunan güncel hâliyle. Variants: stoktaki seçenekleri (beden istendiyse yalnız o bedendekiler).
/// MatchesColor: bu seçeneklerden biri aranan renkte; aranan renk bilinmiyorsa null.
/// </summary>
public sealed record StorefrontSimilarProduct(
    StorefrontCatalogProductModel Product,
    IReadOnlyList<StorefrontCatalogVariantModel> Variants,
    bool? MatchesColor);
