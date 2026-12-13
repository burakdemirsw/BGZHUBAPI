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
/// Ürün sayfasındaki "Bedenimi Bul" (oturum ve telefon istemez). Size verilmezse yalnız bu ürüne beden önerilip önerilemediğine
/// bakılır; verilirse beden hesaplanır. ProductId: ürünün sitedeki numarası.
/// </summary>
public sealed record StorefrontSizeAdviceRequest(string PublicKey, string? ProductId, StorefrontSizeInput? Size = null);

/// <summary>Form: doldurulacak form (bu ürüne beden önerilemiyorsa ya da özellik kapalıysa ikisi de null). Result: önerilen beden.</summary>
public sealed record StorefrontSizeAdviceResponse(StorefrontSizeFormCard? Form = null, StorefrontSizeResultCard? Result = null);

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
