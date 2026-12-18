using System;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Triggers;

// Ürün olayları sitenin ürün bildirimiyle (ve sipariş bildirimiyle okunan satır ürünleriyle) tetiklenir. Stok olayları ürünün
// her varyasyonuna (beden / renk) ayrı bakar, fiyat olayları ürüne. Ürün ya da varyasyon ilk kez okunduğunda (Before null) önceki
// hâli bilinmez: stok olayları karar vermez, yalnız kaydedilir.

/// <summary>Stok azaldı: satıştaki varyasyonun stoğu sınıra ya da altına indi; stok sınırın üstüne çıkınca uyarı sona erer.</summary>
internal sealed class StockBelowTrigger : ISmartAlertStockTrigger
{
    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.StockBelow,
        SmartAlertCodes.Subjects.Product,
        "Stok azaldı",
        "Satıştaki bir ürünün herhangi bir varyasyonunun (beden / renk) stoğu belirlediğiniz adede ya da altına indiğinde haber verir. Stok yeniden artınca uyarı kendiliğinden kapanır.",
        "fa-solid fa-arrow-trend-down",
        "ürünün stoğu azaldı",
        Lifetime: null,
        RepeatSilence: TimeSpan.FromHours(12),
        [new(SmartAlertTriggerCatalog.Keys.Threshold, "Stok sınırı", "adet", "Stok bu adet ya da altına inince haber verilir.", 5, 0, 100_000)],
        SmartAlertTriggerCatalog.AllProducts);

    public SmartAlertDecision Evaluate(SmartAlertStockChange change, SmartAlertAutomationState automation)
    {
        if (change.Before is not { } before || !before.StockDiffers(change.After))
            return SmartAlertDecision.None;

        var limit = automation.Value(SmartAlertTriggerCatalog.Keys.Threshold);
        var stock = change.After.StockQuantity;
        return SmartAlertDecision.OpenIf(change.TracksStock && stock <= limit, () => change.Finding(stock > 0
            ? $"Stokta {SmartAlertText.Count(stock)} adet kaldı (sınır {SmartAlertText.Count(limit)} adet)."
            : $"Stok tükendi (sınır {SmartAlertText.Count(limit)} adet)."));
    }
}

/// <summary>Stok tükendi: satıştaki varyasyonun stoğu sıfıra indi; stok gelince uyarı sona erer.</summary>
internal sealed class StockOutTrigger : ISmartAlertStockTrigger
{
    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.StockOut,
        SmartAlertCodes.Subjects.Product,
        "Stok tükendi",
        "Satıştaki bir ürünün herhangi bir varyasyonunun (beden / renk) stoğu sıfıra indiğinde haber verir. Stok gelince uyarı kendiliğinden kapanır. Stoksuz da satılan ürünler için uyarı gelmez.",
        "fa-solid fa-box-open",
        "ürünün stoğu tükendi",
        Lifetime: null,
        RepeatSilence: TimeSpan.FromHours(12),
        [],
        SmartAlertTriggerCatalog.AllProducts);

    public SmartAlertDecision Evaluate(SmartAlertStockChange change, SmartAlertAutomationState automation)
    {
        if (change.Before is not { } before || !before.StockDiffers(change.After))
            return SmartAlertDecision.None;

        return SmartAlertDecision.OpenIf(
            change.TracksStock && change.After.StockQuantity <= 0,
            () => change.Finding("Stok tükendi; ürün sitede satışta görünüyor."));
    }
}

/// <summary>Stok eklendi: varyasyonun stoğu sınırdaki adetten çok arttı (mal girişi, iade). Haberdir; bir gün sonra sona erer.</summary>
internal sealed class StockAddedTrigger : ISmartAlertStockTrigger
{
    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.StockAdded,
        SmartAlertCodes.Subjects.Product,
        "Stok eklendi",
        "Bir ürünün herhangi bir varyasyonunun (beden / renk) stoğu belirlediğiniz adet kadar ya da daha çok arttığında haber verir (ör. mal girişi, iade).",
        "fa-solid fa-boxes-stacked",
        "ürüne stok eklendi",
        Lifetime: TimeSpan.FromDays(1),
        RepeatSilence: TimeSpan.Zero,
        [new(SmartAlertTriggerCatalog.Keys.MinAdded, "En az artış", "adet", "Stok bu kadar ya da daha çok artınca haber verilir.", 1, 1, 100_000)],
        SmartAlertTriggerCatalog.AllProducts);

    public SmartAlertDecision Evaluate(SmartAlertStockChange change, SmartAlertAutomationState automation)
    {
        if (change.Before is not { } before || change.After.IsRemoved)
            return SmartAlertDecision.None;

        var added = change.After.StockQuantity - before.StockQuantity;
        if (added < automation.Value(SmartAlertTriggerCatalog.Keys.MinAdded))
            return SmartAlertDecision.None;

        return SmartAlertDecision.Open(change.Finding(
            $"Stok {SmartAlertText.Count(before.StockQuantity)} adetten {SmartAlertText.Count(change.After.StockQuantity)} adede çıktı (+{SmartAlertText.Count(added)}).",
            isNewEvent: true));
    }
}

/// <summary>Stoğa yeniden girdi: tükenmiş varyasyonun stoğu geldi. Haberdir; bir gün sonra sona erer.</summary>
internal sealed class BackInStockTrigger : ISmartAlertStockTrigger
{
    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.BackInStock,
        SmartAlertCodes.Subjects.Product,
        "Stoğa yeniden girdi",
        "Tükenmiş bir ürünün ya da varyasyonunun (beden / renk) stoğu yeniden geldiğinde haber verir.",
        "fa-solid fa-box",
        "ürün yeniden stokta",
        Lifetime: TimeSpan.FromDays(1),
        RepeatSilence: TimeSpan.FromHours(12),
        [],
        SmartAlertTriggerCatalog.AllProducts);

    public SmartAlertDecision Evaluate(SmartAlertStockChange change, SmartAlertAutomationState automation)
    {
        if (change.Before is not { } before || before.StockQuantity > 0 || change.After.StockQuantity <= 0 || change.After.IsRemoved)
            return SmartAlertDecision.None;

        return SmartAlertDecision.Open(change.Finding($"Stok yeniden geldi: {SmartAlertText.Count(change.After.StockQuantity)} adet.", isNewEvent: true));
    }
}

/// <summary>
/// Fiyat birden düştü: ürünün fiyatı birkaç gün içinde sınırdaki orandan çok düştü (düşüşten önceki fiyat
/// SmartAlertProduct.ReferencePrice'tadır). Fiyat eski yerine dönünce ya da bir hafta düşük kalınca (kampanyadır) sona erer.
/// </summary>
internal sealed class PriceDropTrigger : ISmartAlertProductTrigger
{
    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.PriceDrop,
        SmartAlertCodes.Subjects.Product,
        "Fiyat birden düştü",
        "Bir ürünün fiyatı birkaç gün içinde belirlediğiniz orandan çok düştüğünde haber verir; yanlış girilen fiyatı satıştan önce yakalarsınız.",
        "fa-solid fa-tag",
        "ürünün fiyatı birden düştü",
        Lifetime: TimeSpan.FromDays(7),
        RepeatSilence: TimeSpan.FromHours(24),
        [new(SmartAlertTriggerCatalog.Keys.Percent, "Düşüş oranı", "%", "Fiyat birkaç gün içinde en az bu oranda düşerse haber verilir.", 50, 10, 99)],
        SmartAlertTriggerCatalog.AllProducts);

    public SmartAlertDecision Evaluate(SmartAlertProductChange change, SmartAlertAutomationState automation)
    {
        var product = change.After;
        if (change.Before is not { } before || !before.PriceDiffers(product) && before.IsActive == product.IsActive)
            return SmartAlertDecision.None;

        var percent = product is { IsActive: true, IsRemoved: false, Price: { } price, ReferencePrice: > 0 and { } reference } && price < reference
            ? (reference - price) / reference * 100
            : 0;
        return SmartAlertDecision.OpenIf(percent >= automation.Value(SmartAlertTriggerCatalog.Keys.Percent), () => change.Finding(
            $"Fiyat {SmartAlertText.Money(product.ReferencePrice!.Value, product.CurrencyCode)} iken "
            + $"{SmartAlertText.Money(product.Price!.Value, product.CurrencyCode)} oldu (%{SmartAlertText.Count((int)Math.Floor(percent))} düşüş)."));
    }
}

/// <summary>
/// Sıfır fiyatlı ürün satışta: satıştaki, stoğu olan (ya da stoksuz da satılan) ürünün en düşük fiyatı sınırda ya da altında.
/// Fiyat düzelince, ürün satıştan kalkınca ya da stoğu bitince sona erer. Siteye yeni eklenen ürün de denetlenir.
/// </summary>
internal sealed class ZeroPriceTrigger : ISmartAlertProductTrigger
{
    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.ZeroPrice,
        SmartAlertCodes.Subjects.Product,
        "Sıfır fiyatlı ürün satışta",
        "Satışta ve stoğu olan bir ürünün fiyatı sıfır (ya da belirlediğiniz tutar veya altı) olduğunda haber verir; yanlış girilen fiyatı satıştan önce düzeltirsiniz.",
        "fa-solid fa-circle-exclamation",
        "ürün sıfır ya da çok düşük fiyatla satışta",
        Lifetime: null,
        RepeatSilence: TimeSpan.FromHours(24),
        [
            new(SmartAlertTriggerCatalog.Keys.MaxPrice, "En yüksek fiyat", "TL",
                "Fiyatı bu tutar ya da altında olan ürün için haber verilir. 0 bırakırsanız yalnız fiyatı sıfır olanlar yakalanır.", 0, 0, 1000)
        ],
        SmartAlertTriggerCatalog.AllProducts);

    public SmartAlertDecision Evaluate(SmartAlertProductChange change, SmartAlertAutomationState automation)
    {
        var product = change.After;
        if (change.Before is { } before && !before.PriceDiffers(product) && !before.StockDiffers(product))
            return SmartAlertDecision.None;

        var isOnSale = product is { IsActive: true, IsRemoved: false } && (product.StockQuantity > 0 || product.SellsWithoutStock);
        var isCheap = product.Price is { } price && price <= automation.Value(SmartAlertTriggerCatalog.Keys.MaxPrice);
        return SmartAlertDecision.OpenIf(isOnSale && isCheap, () =>
        {
            var stock = product.StockQuantity > 0
                ? $"stokta {SmartAlertText.Count(product.StockQuantity)} adet var"
                : "stok olmadan da satılıyor";
            return change.Finding($"Fiyatı {SmartAlertText.Money(product.Price!.Value, product.CurrencyCode)} (en ucuz bedeni / rengi), {stock}.");
        });
    }
}
