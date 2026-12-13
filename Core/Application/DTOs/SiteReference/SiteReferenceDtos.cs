#nullable enable

using System;
using System.Collections.Generic;

namespace Application.DTOs.SiteReference;

/// <summary>Referans firma (yönetim ekranı).</summary>
/// <param name="IsLogoLight">Logo beyaz / açık renkli: ana sayfada koyu zeminde gösterilir.</param>
/// <param name="OrderIndex">Ana sayfadaki sıra (1'den başlar).</param>
public record SiteReferenceResponse(
    Guid Id,
    string Name,
    string? SiteUrl,
    string? LogoUrl,
    bool IsLogoLight,
    int OrderIndex,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Referans ekleme (Id boş) / düzeltme isteği.</summary>
/// <param name="OrderIndex">
/// Referansın alacağı sıra (1'den başlar); diğerleri ona göre kayar. Boşsa yeni kayıt sona eklenir, var olanın yeri değişmez.
/// </param>
public record SaveSiteReferenceRequest(
    Guid? Id,
    string Name,
    string? SiteUrl,
    string? LogoUrl,
    bool IsLogoLight,
    int? OrderIndex,
    bool IsActive = true);

public record DeleteSiteReferenceRequest(Guid Id);

/// <summary>Entegrasyonlar sayfasında görünen eklenti: kod ve iç bilgi taşımaz.</summary>
/// <param name="Category">Eklenti kategorisinin adı (Pazaryeri, Kargo vb.); sayfa firmaları buna göre gruplar.</param>
public record HomeIntegrationResponse(string Name, string? LogoUrl, string Category);

/// <summary>Ana sayfada görünen referans firma.</summary>
public record HomeReferenceResponse(string Name, string? SiteUrl, string? LogoUrl, bool IsLogoLight);

/// <summary>Ana sayfadaki fiyat listesinde görünen lisans; limitlerde 0 = sınırsız, fiyat KDV hariçtir.</summary>
/// <param name="IsCustomPrice">Fiyat yerine "Teklif alın" yazılır.</param>
public record HomePlanResponse(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    decimal MonthlyAiCredits,
    int ApproxAiAnswers,
    int MaxUserCount,
    int MaxConnectedWebsites,
    bool IsCustomPrice,
    IReadOnlyList<string> AppCodes,
    bool IsAiCreditUnlimited);

/// <summary>Ana sayfanın veritabanından gelen bölümleri (giriş istemez).</summary>
public record HomeContentResponse(
    IReadOnlyList<HomeIntegrationResponse> Integrations,
    IReadOnlyList<HomeReferenceResponse> References,
    IReadOnlyList<HomePlanResponse> Plans);
