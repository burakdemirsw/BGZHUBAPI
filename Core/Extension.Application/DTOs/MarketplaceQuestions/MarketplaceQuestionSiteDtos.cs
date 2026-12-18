using System;
using System.Collections.Generic;
using Application.Helpers.SizeAdvice;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Soru & Cevap Merkezi: ürün bilgisinin e-ticaret sitesinden de okunması
// ══════════════════════════════════════════════════════════════

/// <summary>Siteye ne zaman bakılacağı (dbo.MarketplaceQuestionAiSettings.SiteLookupMode).</summary>
public static class MarketplaceQuestionSiteLookupModes
{
    /// <summary>Ürün pazaryerinden okunamazsa (bulunamadı, okunamadı ya da pazaryerinde ürün okuyucu yok) siteye bakılır.</summary>
    public const string Missing = "missing";

    /// <summary>Her soruda siteye de bakılır; AI pazaryerinde yazmayan bilgiyi (ölçü, kumaş, beden tablosu) siteden cevaplar.</summary>
    public const string Always = "always";

    public static readonly IReadOnlyCollection<string> All = [Missing, Always];

    public static bool IsKnown(string? mode) => mode is Missing or Always;
}

/// <summary>Ürün bilgisi okunabilen site: şirketin Eklentiler'de bağlı Ticimax / ikas / Shopify eklentisi.</summary>
/// <param name="CompanyExtensionId">dbo.CompanyExtensions.Id</param>
/// <param name="ProviderCode">Sitenin eklenti kodu (ticimax, ikas, shopify).</param>
/// <param name="Name">Eklentinin adı.</param>
/// <param name="IsEnabled">Eklenti şirkette açık mı; kapalıysa site okunmaz.</param>
public sealed record MarketplaceQuestionSiteOption(Guid CompanyExtensionId, string ProviderCode, string Name, bool IsEnabled);

/// <summary>Soru &amp; Cevap Ayarları → Ürün Bilgisi.</summary>
/// <param name="CompanyExtensionId">Seçili site; seçilmediyse ya da site artık listede yoksa boş.</param>
/// <param name="LookupMode">Siteye ne zaman bakılacağı (<see cref="MarketplaceQuestionSiteLookupModes"/>).</param>
/// <param name="Sites">Seçilebilecek siteler.</param>
public sealed record MarketplaceQuestionSiteSettingsResponse(
    Guid? CompanyExtensionId,
    string LookupMode,
    IReadOnlyList<MarketplaceQuestionSiteOption> Sites);

/// <summary>Ürün Bilgisi ayarını kaydetme.</summary>
/// <param name="CompanyExtensionId">Seçilen site; boşsa site kullanılmaz.</param>
/// <param name="LookupMode">Siteye ne zaman bakılacağı; boşsa kayıtlı değer (ilk kayıtta "missing") korunur.</param>
public sealed record SaveMarketplaceQuestionSiteSettingsRequest(Guid? CompanyExtensionId, string? LookupMode);

/// <summary>Sitede aranacak ürün: önce barkodlar, sonra ürün kodu (sitedeki stok kodu).</summary>
/// <param name="Barcodes">Sorudaki ve pazaryerindeki ürünün barkodları (sırayla denenir).</param>
/// <param name="ProductCode">Sorudaki ürün kodu (Trendyol model kodu, Hepsiburada satıcı stok kodu).</param>
public sealed record MarketplaceQuestionSiteProductQuery(IReadOnlyList<string> Barcodes, string? ProductCode);

/// <summary>Sorunun ürününün sitedeki hâli.</summary>
/// <param name="Text">AI'a verilecek düz metin özet: ad, marka, kategori, açıklama, sitedeki renk / beden durumu. Fiyat yazılmaz.</param>
/// <param name="SizeProduct">Beden hesabının okuduğu ürün: açıklamanın tamamına yakını ve sitedeki seçenekler.</param>
public sealed record MarketplaceQuestionSiteProduct(string Text, SizeAdviceProduct SizeProduct);
