using System.Collections.Generic;
using System.Text.Json;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>Listeleme tool'unun döndürdüğü kaydın türü; dışa aktarmada kolonlar buna göre seçilir.</summary>
public enum MarketplaceListKind
{
    Other = 0,
    Orders = 1,
    Products = 2,
    Claims = 3,
    Questions = 4,
    Customers = 5
}

/// <summary>
/// Bir listeleme tool'unun bütün sayfaları.
/// </summary>
/// <param name="Title">Listenin adı (ör. Trendyol Siparişleri).</param>
/// <param name="Records">Sağlayıcının döndürdüğü kayıtlar, geliş sırasıyla.</param>
/// <param name="IsTruncated">Okuma sınırına varıldı ya da sonraki sayfa okunamadı; liste eksiktir.</param>
/// <param name="ErrorMessage">Hiç sayfa okunamadıysa nedeni; okunduysa null.</param>
public sealed record MarketplaceListResult(
    string Title,
    MarketplaceListKind Kind,
    IReadOnlyList<JsonElement> Records,
    bool IsTruncated,
    string? ErrorMessage = null)
{
    public bool Success => ErrorMessage is null;
}
