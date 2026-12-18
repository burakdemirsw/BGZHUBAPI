using System.Collections.Generic;

namespace Storefront.Application.DTOs.Chat;

/// <summary>Sitenin ürün sayfası açılınca sorulur (oturum istemez). ProductId: ürünün sitedeki numarası.</summary>
public sealed record StorefrontPageToolsRequest(string PublicKey, string? ProductId);

/// <summary>
/// Tools: ürün sayfasına her biri kendi düğmesiyle yan yana konacak araçlar (StorefrontCodes.PageTools), gösterilecekleri sırayla;
/// boşsa düğme çıkmaz. stock_alert yalnız "bu mağazada açık" demektir: tükenen seçenek olup olmadığına widget sayfadan bakar.
/// </summary>
public sealed record StorefrontPageToolsResponse(IReadOnlyList<string> Tools);
