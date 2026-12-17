#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Application.Helpers.SizeAdvice;

/// <summary>Beden sorulan ürün. Description açıklamanın düz metnidir; Variants yalnız satıştaki seçeneklerdir.</summary>
public sealed record SizeAdviceProduct(string? Name, string? Category, string? Description, IReadOnlyList<SizeAdviceVariant> Variants);

/// <summary>Ürünün seçeneği; Label bedeni içerir ("Siyah / M").</summary>
public sealed record SizeAdviceVariant(string Label, bool IsInStock);

/// <summary>Müşterinin bilgileri. IsMale bilinmiyorsa boştur; Preference <see cref="SizePreferences"/> değeridir (boşsa normal).</summary>
public sealed record SizeAdviceCustomer(double? HeightCm, double? WeightKg, BodyGirths Measured, bool? IsMale, string? Preference = null);

/// <summary>Öneri. Status: <see cref="SizeAdviceStatuses"/>; Choice yalnız hesap yapıldıysa doludur.</summary>
public sealed record SizeAdviceResult(string Status, SizeChoice? Choice = null, bool IsInStock = false);

/// <summary>
/// Beden önerisinin ortak giriş noktası (Web Sitesi AI Asistanı ve Soru &amp; Cevap Merkezi). Saf fonksiyondur: ürünü,
/// müşterinin ölçülerini ve cinsiyeti çağıran bulur.
/// </summary>
public static class SizeAdvisor
{
    public static SizeAdviceResult Advise(SizeAdviceProduct product, SizeAdviceCustomer customer, double sizeStepCm)
    {
        var kind = GarmentType.Of(product.Name, product.Category);
        if (kind == GarmentKind.Unsupported)
            return new SizeAdviceResult(SizeAdviceStatuses.Unsupported);

        var labels = product.Variants.Select(v => v.Label).ToList();
        var sizes = SizeScale.Of(labels, customer.IsMale ?? false);
        if (sizes.Count == 0 && (customer.IsMale is not null || SizeScale.Of(labels, isMale: true).Count == 0))
            return new SizeAdviceResult(SizeAdviceStatuses.Unsupported);
        if (customer.IsMale is not { } isMale || !SizeCalculator.HasEnoughInput(kind, customer.HeightCm, customer.WeightKg, customer.Measured))
            return new SizeAdviceResult(SizeAdviceStatuses.NeedsInput);

        var inStock = product.Variants
            .Where(v => v.IsInStock)
            .Select(v => SizeScale.FromLabel(v.Label, isMale)?.Label)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        var choice = SizeCalculator.Choose(new SizeRequest(
            kind,
            isMale,
            sizes,
            inStock,
            GarmentText.Parse(product.Description),
            customer.HeightCm,
            customer.WeightKg,
            customer.Measured,
            SizePreferences.All.Contains(customer.Preference) ? customer.Preference! : SizePreferences.Regular,
            sizeStepCm));

        return new SizeAdviceResult(
            choice.Size is null ? SizeAdviceStatuses.NoSize : SizeAdviceStatuses.Recommended,
            choice,
            choice.Size is not null && inStock.Contains(choice.Size));
    }
}
