using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs;

/// <summary>Sipariş takip sayfasının kullanım verilerindeki kodlar (dbo.OrderTrackingUsageEvents).</summary>
public static class OrderTrackingUsageCodes
{
    public static class EventTypes
    {
        public const string PageOpen = "page_open";
        public const string OrderFound = "order_found";
        public const string CodeSent = "code_sent";
        public const string OrderView = "order_view";
        public const string CargoTrack = "cargo_track";
        public const string InvoiceView = "invoice_view";

        /// <summary>Kampanya şeridine tıklama.</summary>
        public const string BannerClick = "banner_click";

        /// <summary>Önerilen ürüne tıklama.</summary>
        public const string ProductClick = "product_click";

        public const string ReturnStart = "return_start";
        public const string ReturnCreated = "return_created";

        /// <summary>Sayfanın altındaki "Powered by bogazicisoft.com" bağlantısına tıklama.</summary>
        public const string PoweredBy = "powered_by";

        /// <summary>Müşterinin izlediği sırayla, sonda "Powered by" bağlantısı; panel bu sırayla gösterir.</summary>
        public static readonly string[] All =
            [PageOpen, OrderFound, CodeSent, OrderView, CargoTrack, InvoiceView, BannerClick, ProductClick, ReturnStart, ReturnCreated, PoweredBy];
    }

    public static class Sources
    {
        /// <summary>Sitedeki müşteri paneli: sipariş numarası + SMS doğrulaması.</summary>
        public const string Panel = "panel";

        /// <summary>Müşteriye gönderilen sipariş bağlantısı.</summary>
        public const string Link = "link";
    }
}

/// <summary>
/// Müşterinin yaptığı işlem (müşteriye açık). Bağlantıyla gelindiyse Token dolu olur, şirket ve site ondan çözülür;
/// panelde CompanyId ve ExtensionId gönderilir. VisitorId: tarayıcıda üretilen rastgele değer. ReferrerHost: sayfanın
/// açıldığı sitenin alan adı.
/// </summary>
public sealed record OrderTrackingUsageRequest(
    Guid VisitorId,
    string EventType,
    string? Token = null,
    Guid? CompanyId = null,
    Guid? ExtensionId = null,
    string? ReferrerHost = null);

/// <summary>
/// Dönemin kullanımı (Türkiye günü). StartDate / EndDate verilirse o günler (ikisi de dahil, en fazla 366 gün); verilmeyen
/// bitiş bugündür, verilmeyen başlangıç bitişle birlikte son Days gündür.
/// </summary>
public sealed record OrderTrackingUsageStatsRequest(Guid CompanyId, int Days = 30, DateTime? StartDate = null, DateTime? EndDate = null);

public sealed record OrderTrackingUsageSourceResponse(string Source, int VisitorCount, int EventCount);

/// <summary>VisitorCount: işlemi kaç ayrı kişi, EventCount: toplam kaç kez yaptı.</summary>
public sealed record OrderTrackingUsageItemResponse(
    string EventType,
    int VisitorCount,
    int EventCount,
    DateTime? LastEventDate,
    IReadOnlyList<OrderTrackingUsageSourceResponse> Sources);

/// <summary>Dönemin kullanımı; hiç yapılmayan işlem de sıfırla döner.</summary>
public sealed record OrderTrackingUsageStatsResponse(int Days, IReadOnlyList<OrderTrackingUsageItemResponse> Items);
