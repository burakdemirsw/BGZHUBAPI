using System;
using System.Collections.Generic;

namespace Application.DTOs.Plan;

/// <summary>Satılan lisans. Lisansla AI kredisi gelmez (deneme dahil), kredi ayrı satılır.</summary>
/// <param name="Code">Ürün kodu (ör. LIS-SMS).</param>
/// <param name="IsFree">Ücretsiz: aylık ve yıllık fiyatı 0; satın alınmaz, uygulamaları lisanssız açıktır.</param>
public record PlanResponse(
    Guid Id,
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    List<string> AppCodes,
    bool IsTrial,
    int TrialDays,
    bool IsCustomPrice,
    string? Code,
    bool IsFree);

/// <summary>
/// Limitlerde 0 = sınırsız. AppCodes lisansın açtığı uygulamaların kodlarıdır. Lisansla AI kredisi gelmez (deneme dahil).
/// </summary>
/// <param name="Code">Ürün kodu; boş (null) gelirse sıradaki LIS-001 biçimli kod verilir.</param>
public record CreatePlanRequest(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder,
    List<string>? AppCodes = null,
    bool IsTrial = false,
    int TrialDays = 0,
    bool IsCustomPrice = false,
    string? Code = null);

/// <summary>Limitlerde 0 = sınırsız. AppCodes ya da Code boş (null) gelirse lisansın uygulamaları / kodu değişmez.</summary>
public record UpdatePlanRequest(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder,
    bool IsActive,
    List<string>? AppCodes = null,
    bool IsTrial = false,
    int TrialDays = 0,
    bool IsCustomPrice = false,
    string? Code = null);
