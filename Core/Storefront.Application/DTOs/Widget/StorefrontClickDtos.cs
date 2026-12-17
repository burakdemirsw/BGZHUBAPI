using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Ziyaretçinin tıklaması (müşteriye açık). ProductAction: ürün düğmesi (product_details / product_cart / product_site / product_size /
/// product_alert / product_try_on),
/// ProductId: o ürünün sitedeki numarası.
/// Url / Message: o adresi / hazır soruyu taşıyan yönlendirme. Üçü de boşsa sohbeti açmıştır; Placement footer ise
/// "Powered by" bağlantısına tıklamıştır. VisitorId: widget'ın
/// tarayıcıda ürettiği rastgele değer. Placement: launcher / teaser / chat / assistant / product_card / product_sheet / footer / product_page / cart_added.
/// </summary>
public sealed record StorefrontClickRequest(string PublicKey, Guid VisitorId, string Placement, string? Url = null, string? Message = null, string? ProductAction = null, string? ProductId = null);

/// <summary>
/// Panel: dönemin tıklamaları (Türkiye günü). StartDate / EndDate verilirse o günler (ikisi de dahil, en fazla 366 gün);
/// verilmeyen bitiş bugündür, verilmeyen başlangıç bitişle birlikte son Days gündür. ExcludedTypes: rapora katılmayacak
/// tıklama türleri (chat_open, product_details, product_cart, product_site, product_size, product_alert, product_try_on, powered_by ya da yönlendirme
/// türleri order_tracking, link, message); toplamlar, liste ve en çok tıklanan ürünler onlarsız hesaplanır, çıkarılan tür
/// listede satır olarak gelmez.
/// </summary>
public sealed record StorefrontClickStatsRequest(
    int Days = 30,
    IReadOnlyList<string>? ExcludedTypes = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>VisitorCount: kaç ayrı kişi, ClickCount: toplam kaç kez tıkladı.</summary>
public sealed record StorefrontClickCount(int VisitorCount, int ClickCount);

public sealed record StorefrontClickPlacementResponse(string Placement, int VisitorCount, int ClickCount);

/// <summary>
/// Tıklanan bir şey: sohbeti açma (Type = chat_open), ürün düğmesi (product_*), "Powered by" bağlantısı (powered_by) ya da bir yönlendirme. Target: sayfanın adresi / hazır soru.
/// IsRemoved: yönlendirme artık ayarlarda yok, yalnız geçmiş tıklamaları var.
/// </summary>
public sealed record StorefrontClickItemResponse(
    string Type,
    string? Label,
    string? Target,
    bool IsRemoved,
    int VisitorCount,
    int ClickCount,
    DateTime? LastClickDate,
    IReadOnlyList<StorefrontClickPlacementResponse> Placements);

/// <summary>
/// Düğmelerine tıklanan ürün; ad, adres ve görsel ürün dizininden gelir. Details: "Ürünü İncele", Cart: "Sepete ekle",
/// Site: "Sitede aç", Size / Alert / TryOn / Delivery / Combine: ürün sayfasındaki "Bedenimi Bul", "Gelince Haber Ver", "Üzerimde Gör",
/// "Ne Zaman Gelir?" ve "Kombinini Gör" tıklamaları.
/// ClickCount hepsinin toplamıdır.
/// </summary>
public sealed record StorefrontClickProductResponse(
    string Name,
    string? ProductUrl,
    string? ImageUrl,
    int VisitorCount,
    int ClickCount,
    int DetailsClickCount,
    int CartClickCount,
    int SiteClickCount,
    int SizeClickCount,
    int AlertClickCount,
    int TryOnClickCount,
    int DeliveryClickCount = 0,
    int CombineClickCount = 0);

/// <summary>
/// Dönemin tıklamaları. Total: hepsi, Shortcuts: yalnız yönlendirmeler (birden çok yere tıklayan kişi toplamlarda bir kez
/// sayılır). Items: sohbeti açma, ürün düğmeleri, "Powered by" bağlantısı ve bütün yönlendirmeler; hiç tıklanmayan da sıfırla döner.
/// TopProducts: en çok kişinin tıkladığı ürünler.
/// </summary>
public sealed record StorefrontClickStatsResponse(
    int Days,
    StorefrontClickCount Total,
    StorefrontClickCount Shortcuts,
    IReadOnlyList<StorefrontClickItemResponse> Items,
    IReadOnlyList<StorefrontClickProductResponse> TopProducts);
