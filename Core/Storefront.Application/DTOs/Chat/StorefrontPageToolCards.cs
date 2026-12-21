using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Chat;

/// <summary>"Ne Zaman Gelir?" formu (action: estimate_delivery, productId + city). İller widget'taki sabit listedendir.</summary>
public sealed record StorefrontDeliveryFormCard(string ProductId, string ProductName, string? ImageUrl) : StorefrontChatCard;

/// <summary>
/// Ürün sayfasındaki "Ne Zaman Gelir?" penceresi (mağaza müşteriyi sohbete aktarmıyorsa). City verilmezse bu ürün için form istenir
/// (oturum gerekmez); verilirse SessionToken'la tahmini teslim sorulur. ProductId: ürünün sitedeki numarası.
/// </summary>
public sealed record StorefrontDeliveryPageRequest(string PublicKey, string? ProductId, string? City = null, string? SessionToken = null);

/// <summary>
/// Form: bu üründe tarih söylenebiliyorsa dolu; araç ya da düğmesi kapalıysa, ürün yoksa ya da tükendiyse null. Result: tahmini teslim
/// (yalnız City verildiyse; "Sepete ekle" seçenekleri olmadan, Product null). IsContactMissing: ad soyad ya da telefon henüz alınmadı,
/// pencere önce onları ister.
/// </summary>
public sealed record StorefrontDeliveryPageResponse(
    StorefrontDeliveryFormCard? Form = null, StorefrontDeliveryEstimateCard? Result = null, bool IsContactMissing = false);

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

/// <summary>
/// Ürün sayfasındaki "Kombinini Gör" penceresi (mağaza müşteriyi sohbete aktarmıyorsa; sohbete yazılmaz). ProductId: ürünün sitedeki
/// numarası. SessionToken: varsa sepetteki ürünler önerilmez ve ad / telefonun alınıp alınmadığına bakılır.
/// </summary>
public sealed record StorefrontCombinationPageRequest(string PublicKey, string? ProductId, string? SessionToken = null);

/// <summary>
/// Card: önerilen ürünler (pencerede sitede açılır, sepete eklenmez). IsContactMissing: mağaza ad soyad ve telefon istiyor ve biri
/// henüz alınmadı; Card boştur, pencere önce onları alır sonra yeniden sorar.
/// </summary>
public sealed record StorefrontCombinationPageResponse(StorefrontCombinationCard? Card = null, bool IsContactMissing = false);

/// <summary>
/// Ürün sayfasındaki "Gelince Haber Ver" penceresi (mağaza müşteriyi sohbete aktarmıyorsa; sohbete yazılmaz). VariantId verilmezse bu
/// ürünün tükenen seçenekleri istenir (oturum gerekmez); verilirse SessionToken'la istek kaydedilir. Phone: oturumda telefon yoksa
/// SMS'in gideceği numara; Email: haber e-postayla gidecekse adres (kart Channel'ına göre, bkz. StorefrontChatActionRequest).
/// </summary>
public sealed record StorefrontStockAlertPageRequest(
    string PublicKey, string? ProductId, string? VariantId = null, string? Phone = null, string? SessionToken = null, string? Email = null);

/// <summary>
/// Form: tükenen seçenekler (MaskedPhone oturumdaki numara, yoksa pencere sorar); düğme kapalıysa, ürün yoksa ya da bütün seçenekleri
/// stoktaysa null. Result: kaydedilen istek (IsRegistered). IsContactMissing: mağaza ad soyad ve telefon istiyor ve biri henüz
/// alınmadı, pencere önce onları ister.
/// </summary>
public sealed record StorefrontStockAlertPageResponse(
    StorefrontStockAlertCard? Form = null, StorefrontStockAlertCard? Result = null, bool IsContactMissing = false);
