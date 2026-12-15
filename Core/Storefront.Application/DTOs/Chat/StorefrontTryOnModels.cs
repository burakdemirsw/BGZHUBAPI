using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Tahmini görsel için ziyaretçinin verdiği bilgiler (cm / kg). Size: ürünün beden seçeneği (boşsa boy ve kiloya uygun beden
/// düşünülür). Gender: SizeGenders; boşsa üründen ve mağazadan anlaşılır. BodyShape: StorefrontCodes.BodyShapes (isteğe bağlı).
/// Görselin tarifine yalnız bu alanlar girer; ziyaretçinin yazdığı serbest metin girmez.
/// </summary>
public sealed record StorefrontTryOnInput(
    decimal? HeightCm = null,
    decimal? WeightKg = null,
    string? Size = null,
    string? Gender = null,
    string? BodyShape = null);

/// <summary>
/// Tahmini görsel formu (action: create_try_on, productId ve tryOn alanıyla). Sizes ürünün satıştaki beden seçenekleridir.
/// AsksGender: ürünü kimin giyeceği anlaşılamadı, ziyaretçi seçer. Diğer alanlar sohbette yazılanlarla dolu gelir.
/// </summary>
public sealed record StorefrontTryOnFormCard(
    string ProductId,
    string ProductName,
    string? ImageUrl,
    IReadOnlyList<string> Sizes,
    bool AsksGender,
    decimal? HeightCm,
    decimal? WeightKg,
    string? Size,
    string? BodyShape) : StorefrontChatCard;

/// <summary>
/// Tahmini görsel. Status: StorefrontCodes.TryOnCardStatuses. Görsel arka planda hazırlanır: önce "pending" kartı gelir, hazır
/// olunca (ya da oluşturulamazsa) aynı JobId ile yeni mesaj yazılır, widget onu yoklayarak alır. ExpiresAt: "pending" kartında bu
/// saate kadar sonuç gelmediyse widget görselin oluşturulamadığını yazar (API yeniden açıldıysa iş yarıda kalmıştır).
/// Product: hazır görselin altındaki "Sepete ekle" / "Ürünü İncele" için ürünün kartı.
/// </summary>
public sealed record StorefrontTryOnImageCard(
    Guid JobId,
    string Status,
    string ProductId,
    string ProductName,
    string? ProductImageUrl,
    string? ImageUrl,
    decimal HeightCm,
    decimal WeightKg,
    string? Size,
    DateTime? ExpiresAt = null,
    StorefrontProductCard? Product = null) : StorefrontChatCard;

/// <summary>Sıradaki görsel işi. Ziyaretçinin bilgileri yalnız bellekte durur (veritabanına yazılmaz).</summary>
public sealed record StorefrontTryOnJob(Guid ImageId, Guid SessionId, string ProductId, StorefrontTryOnInput Input);
