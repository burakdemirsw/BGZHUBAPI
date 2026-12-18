using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Tahmini görsel için ziyaretçinin verdiği bilgiler (cm / kg). Size: ürünün beden seçeneği (boşsa boy ve kiloya uygun beden
/// düşünülür). Gender: SizeGenders; boşsa üründen ve mağazadan anlaşılır. BodyShape: StorefrontCodes.BodyShapes (isteğe bağlı).
/// UsePhoto: görsel ziyaretçinin fotoğrafında hazırlanır (yalnız giysi değişir); boy ve kilo sorulmaz. Photo: ziyaretçinin formdan
/// seçtiği fotoğraf (base64, yalnız UsePhoto ile); boşsa sohbete gönderdiği son fotoğraf kullanılır. Seçilen fotoğraf sohbete
/// ziyaretçinin mesajı olarak yazılır. Görselin tarifine yalnız bu alanlar girer; ziyaretçinin yazdığı serbest metin girmez.
/// </summary>
public sealed record StorefrontTryOnInput(
    decimal? HeightCm = null,
    decimal? WeightKg = null,
    string? Size = null,
    string? Gender = null,
    string? BodyShape = null,
    bool UsePhoto = false,
    string? Photo = null);

/// <summary>
/// Tahmini görsel formu (action: create_try_on, productId ve tryOn alanıyla). Sizes ürünün satıştaki beden seçenekleridir.
/// AsksGender: ürünü kimin giyeceği anlaşılamadı, ziyaretçi seçer. Diğer alanlar sohbette yazılanlarla dolu gelir.
/// PhotoUrl: ziyaretçinin bu sohbete gönderdiği son fotoğraf; varsa formda seçili gelir (görselde yalnız giysi değişir).
/// AllowsPhoto: görsel ziyaretçinin fotoğrafında hazırlanabilir (iç giyim, mayo gibi ürünlerde hayır); form fotoğraf seçtirir.
/// PhotoRequired: mağaza fotoğrafsız görseli kapattı; form ölçülere göre model seçeneğini göstermez.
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
    string? BodyShape,
    string? PhotoUrl = null,
    bool AllowsPhoto = false,
    bool PhotoRequired = false) : StorefrontChatCard;

/// <summary>
/// Tahmini görsel. Status: StorefrontCodes.TryOnCardStatuses. Görsel arka planda hazırlanır: önce "pending" kartı gelir, hazır
/// olunca (ya da oluşturulamazsa) aynı JobId ile yeni mesaj yazılır, widget onu yoklayarak alır. ExpiresAt: "pending" kartında bu
/// saate kadar sonuç gelmediyse widget görselin oluşturulamadığını yazar (API yeniden açıldıysa iş yarıda kalmıştır).
/// Product: hazır görselin altındaki "Sepete ekle" / "Ürünü İncele" için ürünün kartı. UsesPhoto: ziyaretçinin fotoğrafında
/// hazırlandı (boy ve kilo boştur).
/// </summary>
public sealed record StorefrontTryOnImageCard(
    Guid JobId,
    string Status,
    string ProductId,
    string ProductName,
    string? ProductImageUrl,
    string? ImageUrl,
    decimal? HeightCm,
    decimal? WeightKg,
    string? Size,
    DateTime? ExpiresAt = null,
    StorefrontProductCard? Product = null,
    bool UsesPhoto = false) : StorefrontChatCard;

/// <summary>
/// Sıradaki görsel işi. Ziyaretçinin bilgileri yalnız bellekte durur (veritabanına yazılmaz). PhotoUrl: görselin hazırlanacağı,
/// ziyaretçinin bu sohbete gönderdiği fotoğraf (sunucunun kendi kaydından okunur).
/// IsInChat: sonuç sohbete yazılır; ürün sayfasındaki penceredense (false) yalnız kayıt güncellenir, pencere yoklayarak alır.
/// </summary>
public sealed record StorefrontTryOnJob(
    Guid ImageId, Guid SessionId, string ProductId, StorefrontTryOnInput Input, string? PhotoUrl = null, bool IsInChat = true);

/// <summary>
/// Ürün sayfasındaki "Üzerimde Gör" penceresi (mağaza müşteriyi sohbete aktarmıyorsa; sohbete bir şey yazılmaz). TryOn ve JobId
/// verilmezse bu ürünün formu istenir (oturum gerekmez). TryOn verilirse SessionToken'la görsel sıraya alınır; formdan seçilen
/// fotoğraf sohbete yazılmaz. JobId verilirse sıradaki görselin durumu sorulur (pencere yoklar).
/// </summary>
public sealed record StorefrontTryOnPageRequest(
    string PublicKey, string? ProductId, StorefrontTryOnInput? TryOn = null, Guid? JobId = null, string? SessionToken = null);

/// <summary>
/// Form: bu ürünün formu. Image: sıraya alınan görsel ("pending"); yoklamada yalnız JobId, Status, ImageUrl ve ExpiresAt doludur,
/// pencere ürünü ve ölçüleri ilk karttan bilir. Pencerede "Sepete ekle" yoktur (Product boş). IsContactMissing: mağaza ad soyad ve
/// telefon istiyor ve biri henüz alınmadı, pencere önce onları ister.
/// </summary>
public sealed record StorefrontTryOnPageResponse(
    StorefrontTryOnFormCard? Form = null, StorefrontTryOnImageCard? Image = null, bool IsContactMissing = false);
