#nullable enable

using System;
using System.Collections.Generic;

namespace Application.DTOs.SiteReference;

/// <summary>Referans firma ya da iş ortağı (yönetim ekranı).</summary>
/// <param name="IsLogoLight">Logo beyaz / açık renkli: ana sayfada koyu zeminde gösterilir.</param>
/// <param name="OrderIndex">Türü içindeki sıra (1'den başlar).</param>
/// <param name="Kind">reference / partner (<c>SiteReferenceKinds</c>).</param>
/// <param name="PartnerTitle">İş ortağında logonun yanındaki yazı; referansta boş.</param>
public record SiteReferenceResponse(
    Guid Id,
    string Name,
    string? SiteUrl,
    string? LogoUrl,
    bool IsLogoLight,
    int OrderIndex,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string Kind,
    string? PartnerTitle,
    string? PartnerTitleEn);

/// <summary>Referans / iş ortağı ekleme (Id boş) / düzeltme isteği.</summary>
/// <param name="OrderIndex">
/// Kaydın türü içinde alacağı sıra (1'den başlar); diğerleri ona göre kayar. Boşsa yeni kayıt (ya da türü değişen kayıt)
/// sona eklenir, var olanın yeri değişmez.
/// </param>
/// <param name="Kind">reference / partner; boşsa reference.</param>
/// <param name="PartnerTitle">İş ortağında zorunlu (örn. "Çözüm Ortağı"); referansta yok sayılır.</param>
/// <param name="PartnerTitleEn">İsteğe bağlı İngilizcesi.</param>
public record SaveSiteReferenceRequest(
    Guid? Id,
    string Name,
    string? SiteUrl,
    string? LogoUrl,
    bool IsLogoLight,
    int? OrderIndex,
    bool IsActive = true,
    string? Kind = null,
    string? PartnerTitle = null,
    string? PartnerTitleEn = null);

public record DeleteSiteReferenceRequest(Guid Id);

/// <summary>Entegrasyonlar sayfasında görünen eklenti: kod ve iç bilgi taşımaz.</summary>
/// <param name="Category">Eklenti kategorisinin adı (Pazaryeri, Kargo vb.); sayfa firmaları buna göre gruplar.</param>
public record HomeIntegrationResponse(string Name, string? LogoUrl, string Category);

/// <summary>Ana sayfada görünen referans firma.</summary>
public record HomeReferenceResponse(string Name, string? SiteUrl, string? LogoUrl, bool IsLogoLight);

/// <summary>Ana sayfanın girişinde görünen iş ortağı.</summary>
/// <param name="Title">Logonun yanındaki yazı (örn. "Çözüm Ortağı").</param>
/// <param name="TitleEn">İngilizcesi; boşsa İngilizce sayfada da <paramref name="Title"/> yazılır.</param>
public record HomePartnerResponse(string Name, string? SiteUrl, string? LogoUrl, bool IsLogoLight, string Title, string? TitleEn);

/// <summary>
/// Ana sayfadaki fiyat listesinde görünen lisans; limitlerde 0 = sınırsız, fiyat KDV hariçtir. Lisansla AI kredisi gelmez,
/// kredi ayrı satılır.
/// </summary>
/// <param name="IsCustomPrice">Fiyat yerine "Teklif alın" yazılır.</param>
/// <param name="IsFree">Fiyat yerine "Ücretsiz" yazılır: aylık ve yıllık fiyatı 0, satın alınmaz.</param>
public record HomePlanResponse(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxUserCount,
    int MaxConnectedWebsites,
    bool IsCustomPrice,
    IReadOnlyList<string> AppCodes,
    bool IsFree);

/// <summary>Ana sayfanın veritabanından gelen bölümleri (giriş istemez).</summary>
public record HomeContentResponse(
    IReadOnlyList<HomeIntegrationResponse> Integrations,
    IReadOnlyList<HomeReferenceResponse> References,
    IReadOnlyList<HomePlanResponse> Plans,
    IReadOnlyList<HomePartnerResponse> Partners);
