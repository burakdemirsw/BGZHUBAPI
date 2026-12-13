using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Ziyaretçinin tıklaması (müşteriye açık). ProductAction: ürün düğmesi (product_details / product_cart / product_site).
/// Url / Message: o adresi / hazır soruyu taşıyan yönlendirme. Üçü de boşsa sohbeti açmıştır. VisitorId: widget'ın
/// tarayıcıda ürettiği rastgele değer. Placement: launcher / teaser / chat / assistant / product_card / product_sheet.
/// </summary>
public sealed record StorefrontClickRequest(string PublicKey, Guid VisitorId, string Placement, string? Url = null, string? Message = null, string? ProductAction = null);

/// <summary>Panel: son kaç günün tıklamaları (bugün dahil, Türkiye günü).</summary>
public sealed record StorefrontClickStatsRequest(int Days = 30);

/// <summary>VisitorCount: kaç ayrı kişi, ClickCount: toplam kaç kez tıkladı.</summary>
public sealed record StorefrontClickCount(int VisitorCount, int ClickCount);

public sealed record StorefrontClickPlacementResponse(string Placement, int VisitorCount, int ClickCount);

/// <summary>
/// Tıklanan bir şey: sohbeti açma (Type = chat_open), ürün düğmesi (product_*) ya da bir yönlendirme. Target: sayfanın adresi / hazır soru.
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
/// Dönemin tıklamaları. Total: hepsi, Shortcuts: yalnız yönlendirmeler (birden çok yere tıklayan kişi toplamlarda bir kez
/// sayılır). Items: sohbeti açma, ürün düğmeleri ve bütün yönlendirmeler; hiç tıklanmayan da sıfırla döner.
/// </summary>
public sealed record StorefrontClickStatsResponse(
    int Days,
    StorefrontClickCount Total,
    StorefrontClickCount Shortcuts,
    IReadOnlyList<StorefrontClickItemResponse> Items);
