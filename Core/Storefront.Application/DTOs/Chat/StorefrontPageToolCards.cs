using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Chat;

/// <summary>"Ne Zaman Gelir?" formu (action: estimate_delivery, productId + city). İller widget'taki sabit listedendir.</summary>
public sealed record StorefrontDeliveryFormCard(string ProductId, string ProductName, string? ImageUrl) : StorefrontChatCard;

/// <summary>
/// Bugün verilen siparişin bir ile tahmini teslimi; tarihleri sunucu hesaplar. City il listesindeki yazımıdır, tarihler Türkiye
/// günüdür. RangeText ekrandaki yazıdır ("21-23 Aralık, Pazartesi-Çarşamba"); OccasionNote yaklaşan özel güne yetişiyorsa
/// ("Yılbaşı öncesi elinizde olur."), yoksa null.
/// </summary>
public sealed record StorefrontDeliveryEstimate(string City, DateOnly EarliestDate, DateOnly LatestDate, string RangeText, string? OccasionNote);

/// <summary>
/// Seçilen ile tahmini teslim. Tarihleri sunucu hesaplar, AI üretmez: bugün sipariş verilirse en erken / en geç teslim günü
/// (Türkiye günü). RangeText ekrandaki yazıdır ("21-23 Aralık, Pazartesi-Çarşamba"). OccasionNote: yaklaşan özel güne yetişiyorsa
/// ("Yılbaşı öncesi elinizde olur."), yoksa null. Product: ürünün "Sepete ekle" seçenekleri; ürün okunamadıysa null.
/// </summary>
public sealed record StorefrontDeliveryEstimateCard(
    string ProductId,
    string ProductName,
    string City,
    DateOnly EarliestDate,
    DateOnly LatestDate,
    string RangeText,
    string? OccasionNote,
    StorefrontProductCard? Product) : StorefrontChatCard;

/// <summary>
/// "Kombinini Gör": ürünün yanında önerilenler (add_to_cart). IsCombination: mağazanın sitesinde tanımladığı kombindir; değilse
/// sitenin siparişlerinde bu ürünle birlikte alınanlardır. Products tükenmemiş ürünlerdir, en az biri vardır.
/// </summary>
public sealed record StorefrontCombinationCard(
    string ProductId,
    string ProductName,
    bool IsCombination,
    IReadOnlyList<StorefrontProductCard> Products) : StorefrontChatCard;
