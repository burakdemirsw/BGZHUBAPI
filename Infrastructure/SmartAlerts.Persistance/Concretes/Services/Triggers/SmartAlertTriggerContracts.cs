using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Triggers;

/// <summary>Otomasyonun olayı: tanımı (ekran, bildirim tipi, varsayılanlar) ve değişikliğe verdiği karar.</summary>
internal interface ISmartAlertTrigger
{
    SmartAlertTriggerDefinition Definition { get; }
}

/// <summary>Ürünün fiyatına bakan olay; ürün başına bakılır.</summary>
internal interface ISmartAlertProductTrigger : ISmartAlertTrigger
{
    SmartAlertDecision Evaluate(SmartAlertProductChange change, SmartAlertAutomationState automation);
}

/// <summary>Stoğa bakan olay; ürünün her varyasyonuna (beden / renk) ayrı bakılır.</summary>
internal interface ISmartAlertStockTrigger : ISmartAlertTrigger
{
    SmartAlertDecision Evaluate(SmartAlertStockChange change, SmartAlertAutomationState automation);
}

/// <summary>Siparişe (ya da siparişin müşterisine) bakan olay.</summary>
internal interface ISmartAlertOrderTrigger : ISmartAlertTrigger
{
    SmartAlertDecision Evaluate(SmartAlertOrderChange change, SmartAlertAutomationState automation);
}

internal enum SmartAlertDecisionKind
{
    /// <summary>Uyarıya dokunulmaz.</summary>
    None,

    /// <summary>Uyarı açılır ya da açık uyarının metni yenilenir.</summary>
    Open,

    /// <summary>Açık uyarı sona erer.</summary>
    Resolve
}

/// <summary>Olayın bir konu için kararı.</summary>
internal readonly record struct SmartAlertDecision(SmartAlertDecisionKind Kind, SmartAlertFinding? Finding = null)
{
    public static SmartAlertDecision None => default;

    public static SmartAlertDecision Resolve => new(SmartAlertDecisionKind.Resolve);

    public static SmartAlertDecision Open(SmartAlertFinding finding) => new(SmartAlertDecisionKind.Open, finding);

    /// <summary>Koşul sağlanıyorsa uyarı açılır, sağlanmıyorsa açık uyarı sona erer.</summary>
    public static SmartAlertDecision OpenIf(bool condition, Func<SmartAlertFinding> finding) => condition ? Open(finding()) : Resolve;
}

/// <summary>Ürünün değişiklikten önceki stoğu ve fiyatı.</summary>
internal sealed record SmartAlertProductSnapshot(
    int StockQuantity,
    bool IsActive,
    bool IsRemoved,
    bool SellsWithoutStock,
    decimal? Price,
    string? CurrencyCode)
{
    public static SmartAlertProductSnapshot Of(SmartAlertProduct product)
        => new(product.StockQuantity, product.IsActive, product.IsRemoved, product.SellsWithoutStock, product.Price, product.CurrencyCode);

    /// <summary>Stok ya da satış durumu değişti mi.</summary>
    public bool StockDiffers(SmartAlertProduct product)
        => StockQuantity != product.StockQuantity || IsActive != product.IsActive || IsRemoved != product.IsRemoved
           || SellsWithoutStock != product.SellsWithoutStock;

    /// <summary>Fiyat değişti mi.</summary>
    public bool PriceDiffers(SmartAlertProduct product)
        => Price != product.Price || !string.Equals(CurrencyCode, product.CurrencyCode, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Ürünün okunan son hâli ve önceki hâli; ürün ilk kez okunduysa <see cref="Before"/> null. <see cref="Stock"/> varyasyonlarının
/// stok değişiklikleridir (varyasyonu okunmamış üründe ürünün kendisi).
/// </summary>
internal sealed record SmartAlertProductChange(SmartAlertProductSnapshot? Before, SmartAlertProduct After, IReadOnlyList<SmartAlertStockChange> Stock)
{
    public string SubjectKey => SmartAlertSubjects.Product(After.Id);

    /// <summary>Varyasyonları okundu mu; okunduysa stok olayları ürüne değil varyasyonlara bakar.</summary>
    public bool HasVariants => Stock.Any(s => s.VariantId is not null);

    /// <summary>Önceden bilinen ürünün ya da varyasyonlarından birinin stoğu veya fiyatı değişti mi.</summary>
    public bool HasChanged
        => Before is { } before && (before.StockDiffers(After) || before.PriceDiffers(After))
           || Stock.Any(s => s.Before is { } stock && stock.StockDiffers(s.After));

    /// <summary>Ürün sitede satışta ve stoğu takip ediliyor (stoksuz da satılan ürün stok uyarısı vermez).</summary>
    public bool TracksStock => After is { IsActive: true, IsRemoved: false, SellsWithoutStock: false };

    public SmartAlertFinding Finding(string detail, bool isNewEvent = false)
        => new(SubjectKey, After.Name, detail, After.CompanyExtensionId, After.ProductUrl, isNewEvent);
}

/// <summary>Stoğu izlenen kalemin (varyasyon ya da ürün) stok durumu.</summary>
/// <param name="IsActive">Satışta mı: varyasyonda ürün de varyasyon da satışta.</param>
/// <param name="IsRemoved">Sitede yok: varyasyonda ürün ya da varyasyon kalkmış.</param>
internal sealed record SmartAlertStockState(int StockQuantity, bool IsActive, bool IsRemoved, bool SellsWithoutStock)
{
    /// <summary>Stok ya da satış durumu değişti mi.</summary>
    public bool StockDiffers(SmartAlertStockState after) => this != after;
}

/// <summary>
/// Bir varyasyonun (beden / renk) okunan son stoğu ve önceki stoğu; varyasyon ilk kez okunduysa <see cref="Before"/> null.
/// Varyasyonları okunmamış üründe ürünün kendisidir (<see cref="VariantId"/> null).
/// </summary>
/// <param name="Title">Uyarının başlığı: ürün adı, birden çok varyasyonu varsa yanında varyasyonun adı.</param>
internal sealed record SmartAlertStockChange(
    SmartAlertStockState? Before,
    SmartAlertStockState After,
    Guid ProductId,
    Guid? VariantId,
    string Title,
    Guid CompanyExtensionId,
    string? LinkUrl)
{
    public string SubjectKey => VariantId is { } id ? SmartAlertSubjects.Variant(id) : SmartAlertSubjects.Product(ProductId);

    /// <summary>Satışta ve stoğu takip ediliyor (stoksuz da satılan kalem stok uyarısı vermez).</summary>
    public bool TracksStock => After is { IsActive: true, IsRemoved: false, SellsWithoutStock: false };

    public SmartAlertFinding Finding(string detail, bool isNewEvent = false)
        => new(SubjectKey, Title, detail, CompanyExtensionId, LinkUrl, isNewEvent);
}

/// <summary>Sitenin bildirdiği siparişin son hâli; sipariş ilk kez geldiyse <see cref="Before"/> null.</summary>
/// <param name="IsCancellation">Sipariş iptal edildi (tamamlanmamış sepet ve silinen sipariş iptal sayılmaz).</param>
/// <param name="Total">Siparişin tutarı (kargo dahil, iptal edilen adetler hariç).</param>
/// <param name="Phones">Müşterinin, teslimat ve fatura alıcısının telefonları; yalnız müşteri listesiyle eşleştirmede kullanılır.</param>
/// <param name="Emails">Müşterinin e-postası; yalnız müşteri listesiyle eşleştirmede kullanılır.</param>
/// <param name="Items">
/// Siparişin satırlarındaki, iptal edilmemiş ürünler (sitedeki ürünle eşleşenler) ve varyasyonları (stok kodu ya da barkodla
/// bulunamadıysa null).
/// </param>
internal sealed record SmartAlertOrderChange(
    SmartAlertOrderState? Before,
    SmartAlertOrder After,
    bool IsCancellation,
    decimal Total,
    string? CurrencyCode,
    IReadOnlyList<string?> Phones,
    IReadOnlyList<string?> Emails,
    DateTime Now,
    IReadOnlyList<(Guid ProductId, Guid? VariantId)> Items)
{
    public string SubjectKey => SmartAlertSubjects.Order(After.Id);

    public SmartAlertFinding Finding(string title, string detail, bool isNewEvent = false)
        => new(SubjectKey, title, detail, After.CompanyExtensionId, IsNewEvent: isNewEvent);
}

/// <summary>Şirketin açık otomasyonu, sınırlarının geçerli değerleri, izlenen ürünleri ve müşteri listesi.</summary>
/// <param name="HasStarted">Başlangıç tarihi geldi (ya da yok); gelmediyse olaylara bakılmaz.</param>
internal sealed record SmartAlertAutomationState(
    SmartAlertAutomation Automation,
    ISmartAlertTrigger Trigger,
    IReadOnlyDictionary<string, int> Values,
    SmartAlertProductScope Products,
    SmartAlertCustomerList Customers,
    bool HasStarted)
{
    public SmartAlertTriggerDefinition Definition => Trigger.Definition;

    public int Value(string key) => Values[key];
}

/// <summary>Uyarı konularının anahtarları (dbo.SmartAlerts.SubjectKey).</summary>
internal static class SmartAlertSubjects
{
    private const string ProductPrefix = "product:";

    public static string Product(Guid productId) => $"{ProductPrefix}{productId:N}";

    public static string Variant(Guid variantId) => $"variant:{variantId:N}";

    public static string Order(Guid orderId) => $"order:{orderId:N}";
}
