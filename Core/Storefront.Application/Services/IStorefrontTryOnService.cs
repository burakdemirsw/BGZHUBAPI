using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Tahmini görsel: ziyaretçi bir giysinin kendisinde nasıl duracağını görür. Ziyaretçi sohbete fotoğrafını gönderdiyse görsel o
/// fotoğrafta, yalnız giysi değiştirilerek hazırlanır; göndermediyse ürünün kendi fotoğraflarından, ziyaretçinin boy, kilo, beden
/// ve vücut tipindeki bir model üzerinde üretilir (IImageGenerationService). Mağaza Ayarlar → Görünüm → Sohbet araçları'ndan açar
/// ve günlük sınırını belirler; AI kredisi harcar. Görsel arka planda hazırlanır, hazır olunca sohbete yeni mesajla yazılır.
/// </summary>
public interface IStorefrontTryOnService
{
    /// <summary>Sunucuda görsel üretme çalışıyor mu.</summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

    /// <summary>Mağaza açmış ve sunucuda çalışıyor (asistanın aracı yalnız o zaman verilir).</summary>
    Task<bool> IsEnabledAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasında "Üzerimde Gör" gösterilsin mi: özellik açık, ürün giyilebilir bir giysi, bugünün sınırı dolmamış ve kredi var.
    /// Dizindeki bilgiyle karar verir, site okunmaz.
    /// </summary>
    Task<bool> CanOfferAsync(StorefrontWidget widget, string productName, string? productCategory, CancellationToken cancellationToken = default);

    /// <summary>Bugün (Türkiye günü) günlük sınıra sayılan görsel sayısı.</summary>
    Task<int> CountTodayAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asistanın aracı: formu sohbette yazılanlarla ve ziyaretçinin sohbete gönderdiği son fotoğrafla doldurur. Ürün giyilebilir bir
    /// giysi değilse (ayakkabı, aksesuar, çocuk ürünü) STOREFRONT_205, geçersiz ölçüde STOREFRONT_206 fırlatır.
    /// </summary>
    Task<StorefrontTryOnFormCard> CreateFormAsync(
        StorefrontWidget widget,
        StorefrontChatSession session,
        StorefrontCatalogProductModel product,
        StorefrontTryOnInput input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// create_try_on işlemi. Ürün sayfasındaki "Üzerimde Gör"den gelen istekte (IsProductPage) formu gösterir; ziyaretçinin adı ya da
    /// telefonu yoksa STOREFRONT_129 fırlatır. Form gönderildiyse sınıra ve krediye bakar, işi sıraya alır ve "hazırlanıyor" kartını
    /// döner. Kapalıysa STOREFRONT_202, günlük sınır dolduysa 203, aynı sohbette görsel hazırlanıyorsa 204 fırlatır.
    /// </summary>
    Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki pencere (mağaza müşteriyi sohbete aktarmıyorsa): ürünün formu. Oturum yoksa sohbetteki fotoğraf seçili gelmez.
    /// Düğme ya da özellik kapalıysa ya da kredi yoksa STOREFRONT_202, günlük sınır dolduysa 203, ürün giysi değilse 205 fırlatır.
    /// </summary>
    Task<StorefrontTryOnFormCard> FindPageFormAsync(
        StorefrontWidget widget, StorefrontChatSession? session, string? productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Penceredeki form gönderildi: HandleAsync gibi görseli sıraya alır ve "hazırlanıyor" kartını döner; formdan seçilen fotoğraf ve
    /// hazırlanan görsel sohbete yazılmaz. Mağaza istiyorsa ad ya da telefon yoksa STOREFRONT_129 fırlatır.
    /// </summary>
    Task<StorefrontTryOnImageCard> CreatePageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, StorefrontTryOnInput input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Pencerenin yokladığı görselin durumu (yalnız aynı oturumun işi): JobId, Status, ImageUrl ve ExpiresAt dolu; bulunamazsa null.
    /// Süresinde hazırlanmayan iş "failed" döner.
    /// </summary>
    Task<StorefrontTryOnImageCard?> FindPageImageAsync(
        StorefrontWidget widget, StorefrontChatSession session, Guid jobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sıradaki işi yapar: görseli üretir, saklar ve sohbete yazar (pencerenin işinde yalnız kaydı günceller). Oluşturulamazsa sohbete
    /// nedenini yazar (hata fırlatmaz).
    /// </summary>
    Task ProcessAsync(StorefrontTryOnJob job, CancellationToken cancellationToken = default);
}

/// <summary>
/// Tahmini görsel işlerinin bellekteki sırası. Sıra kalıcı değildir: API kapanınca kaybolan iş "hazırlanıyor" kartının süresi
/// dolunca oluşturulamadı sayılır, günlük sınıra sayılmaz.
/// </summary>
public interface IStorefrontTryOnQueue
{
    /// <summary>Sıra doluysa false.</summary>
    bool TryEnqueue(StorefrontTryOnJob job);
}
