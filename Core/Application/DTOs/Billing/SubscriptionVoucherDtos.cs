#nullable enable

using System;

namespace Application.DTOs.Billing;

/// <summary>dbo.SubscriptionVouchers.DiscountType</summary>
public static class SubscriptionVoucherTypes
{
    /// <summary>Yüzde indirim (1 - 99).</summary>
    public const string Percent = "PERCENT";

    /// <summary>Tutar indirimi (KDV hariç, çekin para biriminde).</summary>
    public const string Amount = "AMOUNT";

    public static bool IsValid(string? type) => type is Percent or Amount;
}

/// <summary>Lisanslar &gt; Hediye Çekleri listesinin satırı (yalnız Sistem Yöneticisi).</summary>
/// <param name="CompanyId">Çeki yalnız bu şirket kullanır; boşsa herkese açık.</param>
/// <param name="MaxUses">Toplam kullanım hakkı; 0 = sınırsız.</param>
/// <param name="UsedCount">Ödenen ve onay bekleyen havale ödemelerinde kullanımı.</param>
public record SubscriptionVoucherResponse(
    Guid Id,
    string Code,
    string? Name,
    string DiscountType,
    decimal DiscountValue,
    string CurrencyCode,
    decimal MinAmount,
    bool AppliesToCredit,
    Guid? CompanyId,
    string? CompanyName,
    DateTime? StartDate,
    DateTime? EndDate,
    int MaxUses,
    int UsedCount,
    bool IsActive,
    DateTime CreatedDate);

/// <summary>
/// Hediye çekini açar (Id boş) ya da kaydeder. CompanyId çekin geçtiği şirkettir (oturumdaki şirket değil); boşsa herkese açık.
/// Tarihler gün olarak okunur, bitiş günü dahildir.
/// </summary>
public record SaveSubscriptionVoucherRequest(
    Guid? Id,
    string? Code,
    string? Name,
    string? DiscountType,
    decimal DiscountValue,
    string? CurrencyCode,
    decimal MinAmount,
    bool AppliesToCredit,
    Guid? CompanyId,
    DateTime? StartDate,
    DateTime? EndDate,
    int MaxUses,
    bool IsActive);

public record DeleteSubscriptionVoucherRequest(Guid Id);

/// <summary>Sepette kullanılabileceği denetlenmiş çekin indirim kuralları (ödeme hesabı için).</summary>
public record SubscriptionVoucherTerms(
    Guid Id,
    string Code,
    string DiscountType,
    decimal DiscountValue,
    string CurrencyCode,
    decimal MinAmount,
    bool AppliesToCredit);
