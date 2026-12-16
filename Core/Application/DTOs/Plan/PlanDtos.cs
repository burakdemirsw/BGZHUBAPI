using System;
using System.Collections.Generic;

namespace Application.DTOs.Plan;

/// <param name="ApproxAiAnswers">Aylık krediyle alınabilecek yaklaşık AI cevabı.</param>
/// <param name="Code">Ürün kodu (ör. LIS-SMS).</param>
public record PlanResponse(
    Guid Id,
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    decimal MonthlyAiCredits,
    int ApproxAiAnswers,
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
    bool IsAiCreditUnlimited,
    string? Code);

/// <summary>Limitlerde 0 = sınırsız; aylık AI kredisinde 0 = yok. AppCodes lisansın açtığı uygulamaların kodlarıdır.</summary>
/// <param name="Code">Ürün kodu; boş (null) gelirse sıradaki LIS-001 biçimli kod verilir.</param>
public record CreatePlanRequest(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    decimal MonthlyAiCredits,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder,
    List<string>? AppCodes = null,
    bool IsTrial = false,
    int TrialDays = 0,
    bool IsCustomPrice = false,
    bool IsAiCreditUnlimited = false,
    string? Code = null);

/// <summary>Limitlerde 0 = sınırsız. AppCodes ya da Code boş (null) gelirse lisansın uygulamaları / kodu değişmez.</summary>
public record UpdatePlanRequest(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    decimal MonthlyAiCredits,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder,
    bool IsActive,
    List<string>? AppCodes = null,
    bool IsTrial = false,
    int TrialDays = 0,
    bool IsCustomPrice = false,
    bool IsAiCreditUnlimited = false,
    string? Code = null);
