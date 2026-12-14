using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Storefront.Application.DTOs.Payment;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Kapıda ödemenin ücret aralıkları ve üst limiti: kayıt, denetim, hesap ve asistana verilen metin. Limit ve aralıklar ürünlerin
/// toplamına göredir (ücretin kendisi hesaba girmez).
/// </summary>
internal static class StorefrontCashOnDeliveryRules
{
    public const int MaxTiers = 10;
    private const decimal MaxAmount = 10_000_000m;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Kayıtlı aralıklar, küçükten büyüğe; okunamayan kayıt ücretsiz sayılır.</summary>
    public static IReadOnlyList<StorefrontPaymentFeeTier> ReadTiers(StorefrontPaymentMethodMapping? mapping)
    {
        if (string.IsNullOrWhiteSpace(mapping?.FeeTiersJson))
            return [];

        try
        {
            return (JsonSerializer.Deserialize<List<StorefrontPaymentFeeTier>>(mapping.FeeTiersJson, Json) ?? [])
                .OrderBy(t => t.MinAmount)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Panelden gelen limit ve aralıkları denetleyip eşlemeye yazar (kaydetmez).</summary>
    public static void Apply(StorefrontPaymentMethodMapping mapping, StorefrontCashOnDeliverySettings settings, string methodName)
    {
        if (settings.MaxOrderAmount is { } limit && !IsAmount(limit, allowZero: false))
            throw StorefrontErrors.PaymentFeeInvalid(methodName, "üst limit 0'dan büyük olmalıdır.");

        var tiers = (settings.FeeTiers ?? []).OrderBy(t => t.MinAmount).ToList();
        if (tiers.Count > MaxTiers)
            throw StorefrontErrors.PaymentFeeInvalid(methodName, $"en fazla {MaxTiers} ücret aralığı girilebilir.");

        for (var i = 0; i < tiers.Count; i++)
        {
            var tier = tiers[i];
            if (!IsAmount(tier.MinAmount, allowZero: true) || !IsAmount(tier.MaxAmount, allowZero: false) || !IsAmount(tier.Fee, allowZero: true))
                throw StorefrontErrors.PaymentFeeInvalid(methodName, "ücret aralığındaki tutarlar geçerli değil.");
            if (tier.MaxAmount <= tier.MinAmount)
                throw StorefrontErrors.PaymentFeeInvalid(methodName, "bitiş değeri başlangıç değerinden büyük olmalıdır.");
            // Aralıklar bitişiktir: boşluk ya da çakışma hangi ücretin alınacağını belirsiz bırakır.
            if (i > 0 && tier.MinAmount != tiers[i - 1].MaxAmount)
                throw StorefrontErrors.PaymentFeeInvalid(methodName, $"her aralık öncekinin bittiği tutardan ({Amount(tiers[i - 1].MaxAmount)} TL) başlamalıdır.");
        }

        mapping.MaxOrderAmount = settings.MaxOrderAmount;
        mapping.FeeTiersJson = tiers.Count == 0 ? null : JsonSerializer.Serialize(tiers, Json);
    }

    /// <summary>Ürün toplamına düşen ücret; ortak sınırdaki tutar alttaki aralığındır.</summary>
    public static decimal GetFee(StorefrontPaymentMethodOption option, decimal productTotal)
        => option.FeeTiers.FirstOrDefault(t => productTotal >= t.MinAmount && productTotal <= t.MaxAmount)?.Fee ?? 0m;

    /// <summary>Yöntem bu sepet tutarında kullanılabilir mi (üst limit dahil).</summary>
    public static bool IsWithinLimit(StorefrontPaymentMethodOption option, decimal productTotal)
        => option.MaxOrderAmount is not { } limit || productTotal <= limit;

    /// <summary>Asistana: "900 TL'ye kadar 25 TL, 900 TL üzerinden 1.885 TL'ye kadar 40 TL ücret eklenir; …". Ayar yoksa null.</summary>
    public static string? Describe(StorefrontPaymentMethodOption option)
    {
        var parts = new List<string>();
        if (option.FeeTiers.Count > 0)
        {
            var tiers = option.FeeTiers.Select(t => t.MinAmount == 0
                ? $"ürün toplamı {Amount(t.MaxAmount)} TL'ye kadar (dahil) {FeeText(t.Fee)}"
                : $"{Amount(t.MinAmount)} TL'nin üzerinden {Amount(t.MaxAmount)} TL'ye kadar (dahil) {FeeText(t.Fee)}");
            parts.Add(string.Join(", ", tiers));
        }
        if (option.MaxOrderAmount is { } limit)
            parts.Add($"ürün toplamı {Amount(limit)} TL'yi aşan siparişte kullanılamaz");
        return parts.Count == 0 ? null : $"{option.Name}: {string.Join("; ", parts)}.";
    }

    private static string FeeText(decimal fee) => fee == 0 ? "ücretsiz" : $"{Amount(fee)} TL ücret";

    /// <summary>"1.885" ya da kuruşluysa "1.885,50".</summary>
    private static string Amount(decimal value) => value.ToString(value == decimal.Truncate(value) ? "N0" : "N2", Turkish);

    /// <summary>En fazla iki ondalıklı, sınırlar içinde bir tutar mı.</summary>
    private static bool IsAmount(decimal value, bool allowZero)
        => (allowZero ? value >= 0 : value > 0) && value <= MaxAmount && decimal.Round(value, 2) == value;
}
