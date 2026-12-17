using System;
using System.Collections.Generic;

namespace CartReminder.Application.DTOs;

/// <summary>Hatırlatmayla birlikte sitede açılacak hediye çekinin ayarları.</summary>
/// <param name="DiscountType">"amount" (tutar) ya da "percent" (oran).</param>
/// <param name="DiscountValue">İndirim tutarı ya da yüzdesi.</param>
/// <param name="MinimumAmount">Çekin geçeceği en az alışveriş tutarı; 0: sınır yok.</param>
/// <param name="ValidDays">Çek SMS'in gittiği günden başlayarak bu kadar gün geçer.</param>
/// <param name="CodePrefix">Kodun başı; ardına rastgele 8 hane eklenir.</param>
/// <param name="CategoryCode">Çekin geçtiği kategori; boşsa bütün kategoriler.</param>
/// <param name="BrandCode">Çekin geçtiği marka; boşsa bütün markalar.</param>
public sealed record CartReminderVoucherSettingResponse(
    bool IsEnabled,
    string DiscountType,
    decimal DiscountValue,
    decimal MinimumAmount,
    int ValidDays,
    int UsageCount,
    string CodePrefix,
    bool AllowDiscountedProducts,
    bool IsCombinable,
    bool HasFreeShipping,
    string? CategoryCode,
    string? CategoryName,
    string? BrandCode,
    string? BrandName,
    bool IsWebActive,
    bool IsMobileActive,
    bool IsAndroidActive,
    bool IsIosActive);

/// <summary>Hediye çeki ayarlarını kaydeder; alanların anlamı <see cref="CartReminderVoucherSettingResponse"/> ile aynıdır.</summary>
public sealed record SaveCartReminderVoucherRequest(
    bool IsEnabled,
    string DiscountType,
    decimal DiscountValue,
    decimal MinimumAmount,
    int ValidDays,
    int UsageCount,
    string CodePrefix,
    bool AllowDiscountedProducts,
    bool IsCombinable,
    bool HasFreeShipping,
    string? CategoryCode,
    string? BrandCode,
    bool IsWebActive,
    bool IsMobileActive,
    bool IsAndroidActive,
    bool IsIosActive);

/// <summary>Sitedeki kategori ya da marka. Kategorinin adı üst kategorileriyle yazılır ("Giyim › Elbise").</summary>
public sealed record CartReminderVoucherScope(string Code, string Name);

/// <summary>Çekin sınırlanabileceği kategoriler ve markalar (sitenin aktif kayıtları).</summary>
public sealed record CartReminderVoucherScopesResponse(
    List<CartReminderVoucherScope> Categories,
    List<CartReminderVoucherScope> Brands);

/// <summary>Sitede bir müşteriye açılacak çek.</summary>
/// <param name="CustomerCode">Sitedeki üye kodu; üyesiz siparişte null.</param>
/// <param name="EndDate">Çekin geçtiği son gün (Türkiye günü).</param>
public sealed record CartReminderVoucherIssue(
    string? CustomerCode,
    string? CustomerName,
    DateOnly EndDate,
    CartReminderVoucherSettingResponse Setting);
