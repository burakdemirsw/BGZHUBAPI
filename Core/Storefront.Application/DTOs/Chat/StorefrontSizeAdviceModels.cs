using System.Collections.Generic;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Beden önerisi için ziyaretçinin verdiği bilgiler (cm / kg). Gender ve Preference SizeGenders /
/// SizePreferences değerleridir; boşsa cinsiyet üründen ve mağazadan anlaşılır, tercih "normal" sayılır.
/// </summary>
public sealed record StorefrontSizeInput(
    decimal? HeightCm = null,
    decimal? WeightKg = null,
    decimal? ChestCm = null,
    decimal? WaistCm = null,
    decimal? HipCm = null,
    string? Gender = null,
    string? Preference = null);

/// <summary>
/// Beden önerisinin sonucu. Status: SizeAdviceStatuses. Card gösterilecek karttır (bilgi eksikse form);
/// Summary ziyaretçiye söylenecek cümle, öneri yapılamıyorsa nedenidir.
/// </summary>
public sealed record StorefrontSizeAdvice(string Status, string Summary, StorefrontChatCard? Card = null);

/// <summary>
/// Ürün sayfasındaki "Bedenimi Bul". Size verilmezse bu ürüne beden önerilip önerilemediği sorulur (sayfa açılışında, oturumsuz).
/// Mağaza müşteriyi sohbete aktarmıyorsa pencere SessionToken'la sorar ve ölçüleri Size'da gönderir; aktarıyorsa beden sohbette
/// hesaplanır (action: recommend_size). ProductId: ürünün sitedeki numarası.
/// </summary>
public sealed record StorefrontSizeAdviceRequest(
    string PublicKey, string? ProductId, StorefrontSizeInput? Size = null, string? SessionToken = null);

/// <summary>
/// Form: bu ürüne beden önerilebiliyorsa dolu; önerilemiyorsa ya da özellik kapalıysa null (düğme çıkmaz). Result: önerilen beden
/// (yalnız Size verildiyse). IsContactMissing: mağaza ad ve telefon istiyor ve biri henüz alınmadı, pencere önce onları ister.
/// </summary>
public sealed record StorefrontSizeAdviceResponse(
    StorefrontSizeFormCard? Form = null, StorefrontSizeResultCard? Result = null, bool IsContactMissing = false);

/// <summary>
/// Beden önerisi formu (action: recommend_size, productId ve size alanıyla). AsksGender: ürünün kadın mı erkek mi
/// olduğu anlaşılamadı, ziyaretçi seçer.
/// </summary>
public sealed record StorefrontSizeFormCard(
    string ProductId,
    string ProductName,
    string? ImageUrl,
    bool AsksGender,
    decimal? HeightCm,
    decimal? WeightKg) : StorefrontChatCard;

/// <summary>
/// Önerilen beden. Bedeni sunucu hesaplar, AI üretmez. Size boşsa üründe uygun beden yoktur. Confidence:
/// SizeConfidences. Product yalnız önerilen (ve varsa diğer) bedenin seçeneklerini taşır; "Sepete ekle"
/// bu seçeneklerle çalışır.
/// </summary>
public sealed record StorefrontSizeResultCard(
    string ProductId,
    string ProductName,
    string? Size,
    string Confidence,
    string Summary,
    IReadOnlyList<string> Reasons,
    string? AlternativeSize,
    string? AlternativeNote,
    bool IsInStock,
    StorefrontProductCard? Product) : StorefrontChatCard;
