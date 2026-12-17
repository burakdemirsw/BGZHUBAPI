using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Order;

// ══════════════════════════════════════════════════════════════════════════════
// Uyarlayıcı: sitenin kendi sepetleri (IStorefrontSiteCartGateway)
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>Sitedeki sepet. Date sitenin saatidir (Türkiye). Üye değilse MemberId boştur.</summary>
public record StorefrontGatewaySiteCart(
    string ExternalId,
    DateTime Date,
    string? MemberId,
    string? MemberName,
    string? MemberEmail,
    IReadOnlyList<StorefrontGatewaySiteCartLine> Lines);

/// <summary>
/// Sepetteki ürün. UnitPrice KDV dahildir. ExternalProductId ürün dizinindeki kimliktir (görsel ve bağlantı oradan okunur);
/// ImageUrl sitenin verdiği görseldir, dizinde ürün yoksa kullanılır.
/// </summary>
public record StorefrontGatewaySiteCartLine(
    string? ExternalProductId,
    string ProductName,
    string? StockCode,
    string? ImageUrl,
    decimal Quantity,
    decimal UnitPrice,
    string? CurrencyCode);

/// <summary>Okunan sepetler; IsTruncated: aralıkta okunabilenden fazla sepet var, en yeniler döndü.</summary>
public record StorefrontGatewaySiteCartPage(IReadOnlyList<StorefrontGatewaySiteCart> Carts, bool IsTruncated);

// ══════════════════════════════════════════════════════════════════════════════
// Panel: Siparişler → Sitedeki Sepetler
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>Sepetin sahibi: sitede üye olan ya da üye olmadan alışveriş yapan ziyaretçi.</summary>
public static class StorefrontSiteCartOwners
{
    public const string Member = "member";
    public const string Guest = "guest";
}

/// <summary>
/// Panel: sitenin kendi sepetleri, sohbeti kullanmayan ziyaretçilerinkiler dahil. Şirket istekte gelmez. Search: üye adı,
/// e-posta, ürün adı, stok kodu. Owner: <see cref="StorefrontSiteCartOwners"/>, boş hepsi. Tarihler sepetin sitedeki tarihine
/// göre Türkiye günüdür (bitiş dahil); boşsa son 7 gün. Fresh: siteden yeniden okunur (yoksa birkaç dakikalık son okuma
/// kullanılır).
/// </summary>
public record StorefrontSiteCartListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Owner = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    bool Fresh = false);

public record StorefrontSiteCartLineResponse(
    string ProductName,
    string? StockCode,
    string? ImageUrl,
    string? ProductUrl,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

/// <summary>Listedeki sepet; ürünleri de taşır (ayrıntı penceresi siteye yeniden sormaz). Total KDV dahildir.</summary>
public record StorefrontSiteCartListItemResponse(
    string Id,
    DateTime CartDate,
    bool IsMember,
    string? CustomerName,
    string? CustomerEmail,
    string ProductSummary,
    decimal ItemCount,
    decimal Total,
    string CurrencyCode,
    IReadOnlyList<StorefrontSiteCartLineResponse> Lines);

/// <summary>Arama ve tarihe uyan sepetlerin dağılımı (seçili sahipten bağımsız).</summary>
public record StorefrontSiteCartCountsResponse(int All, int Member, int Guest);

/// <summary>
/// IsSupported: şirketin bağlı sitesinden sepet okunabiliyor; değilse liste boştur ve SupportedPlatforms okunabilen siteleri
/// sayar. IsTruncated: aralıkta okunabilenden fazla sepet var, en yeniler listelendi. ReadDate: sepetlerin siteden okunduğu an
/// (UTC).
/// </summary>
public record StorefrontSiteCartListResponse(
    bool IsSupported,
    IReadOnlyList<string> SupportedPlatforms,
    IReadOnlyList<StorefrontSiteCartListItemResponse> Items,
    int TotalCount,
    StorefrontSiteCartCountsResponse Counts,
    bool IsTruncated,
    DateTime? ReadDate);
