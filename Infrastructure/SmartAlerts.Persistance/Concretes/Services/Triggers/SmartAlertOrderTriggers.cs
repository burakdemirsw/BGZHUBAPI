using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Triggers;

// Sipariş olayları sitenin sipariş bildirimiyle tetiklenir; sipariş siteden okunur, müşteri bilgisi yalnız eşleştirmede kullanılır.

/// <summary>Yeni sipariş geldi: satışa sayılan sipariş ilk kez bildirildi (ya da tamamlanmamış sepet siparişe döndü).</summary>
internal sealed class OrderCreatedTrigger : ISmartAlertOrderTrigger
{
    /// <summary>Bundan eski sipariş "yeni" sayılmaz (ör. eski siparişin güncellenmesi ilk kez bildirildi).</summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(1);

    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.OrderCreated,
        SmartAlertCodes.Subjects.Order,
        "Yeni sipariş geldi",
        "Sitenize yeni sipariş geldiğinde haber verir. Tutar sınırı koyarsanız yalnız büyük siparişler için gelir.",
        "fa-solid fa-cart-plus",
        "yeni sipariş geldi",
        Lifetime: TimeSpan.FromDays(1),
        RepeatSilence: TimeSpan.Zero,
        [
            new(SmartAlertTriggerCatalog.Keys.MinTotal, "En az tutar", "TL",
                "Sipariş tutarı (kargo dahil) bu kadar ya da üstündeyse haber verilir. 0 bırakırsanız her siparişte gelir.", 0, 0, 1_000_000)
        ],
        SmartAlertTriggerCatalog.OrderProducts);

    public SmartAlertDecision Evaluate(SmartAlertOrderChange change, SmartAlertAutomationState automation)
    {
        var order = change.After;
        var wasNotSale = change.Before is null or { StatusCode: SmartAlertCodes.OrderStatuses.Cancelled, CancelledDate: null };
        if (!wasNotSale || order.StatusCode == SmartAlertCodes.OrderStatuses.Cancelled || order.OrderDate < change.Now - MaxAge
            || change.Total < automation.Value(SmartAlertTriggerCatalog.Keys.MinTotal))
            return SmartAlertDecision.None;

        var detail = $"Tutar {SmartAlertText.Money(change.Total, change.CurrencyCode)} · {SmartAlertText.DateTime(order.OrderDate)}.";
        if (SmartAlertOrderText.Products(order.Lines.Select(l => l.ProductName)) is { } products)
            detail += $" {products}";
        return SmartAlertDecision.Open(change.Finding(SmartAlertOrderText.Title(order.OrderNumber), detail, isNewEvent: true));
    }
}

/// <summary>
/// Sipariş iptal edildi: satıştaki sipariş iptale döndü (tamamlanmamış sepet ve silinen sipariş iptal sayılmaz). Haberdir; üç gün
/// sonra ya da iptal geri alınınca sona erer.
/// </summary>
internal sealed class OrderCancelledTrigger : ISmartAlertOrderTrigger
{
    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.OrderCancelled,
        SmartAlertCodes.Subjects.Order,
        "Sipariş iptal edildi",
        "Bir sipariş iptal edildiğinde haber verir; iptali müşteri ya da siz yapmış olabilirsiniz. Tamamlanmamış sepet ve silinen sipariş iptal sayılmaz.",
        "fa-solid fa-ban",
        "sipariş iptal edildi",
        Lifetime: TimeSpan.FromDays(3),
        RepeatSilence: TimeSpan.Zero,
        [],
        SmartAlertTriggerCatalog.OrderProducts);

    public SmartAlertDecision Evaluate(SmartAlertOrderChange change, SmartAlertAutomationState automation)
    {
        var order = change.After;
        if (!change.IsCancellation)
            return order.StatusCode == SmartAlertCodes.OrderStatuses.Cancelled ? SmartAlertDecision.None : SmartAlertDecision.Resolve;

        // Zaten iptal bilinen sipariş yeniden bildirilince uyarı yeniden açılmaz.
        if (change.Before is { StatusCode: SmartAlertCodes.OrderStatuses.Cancelled })
            return SmartAlertDecision.None;

        var detail = $"Sipariş tarihi {SmartAlertText.DateTime(order.OrderDate)} · Tutar {SmartAlertText.Money(change.Total, change.CurrencyCode)}.";
        if (SmartAlertOrderText.Products(order.Lines.Select(l => l.ProductName)) is { } products)
            detail += $" {products}";
        return SmartAlertDecision.Open(change.Finding(SmartAlertOrderText.Title(order.OrderNumber), detail, isNewEvent: true));
    }
}

/// <summary>
/// Listemdeki müşteri sipariş verdi: siparişin müşterisi otomasyonun listesinde (telefon ya da e-postayla tanınır). Sipariş kargoya
/// verilince, iptal edilince ya da bir hafta geçince sona erer.
/// </summary>
internal sealed class ListedCustomerOrderTrigger : ISmartAlertOrderTrigger
{
    /// <summary>Bundan eski siparişin güncellenmesi uyarı açmaz.</summary>
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

    public SmartAlertTriggerDefinition Definition { get; } = new(
        SmartAlertCodes.Triggers.BlacklistOrder,
        SmartAlertCodes.Subjects.Customer,
        "Listemdeki müşteri sipariş verdi",
        "Listenize eklediğiniz bir müşteriden sipariş gelince, siz kargoya vermeden önce haber verir (ör. kara liste, önemli müşteriler). Müşteri siparişteki telefonundan ya da e-postasından tanınır.",
        "fa-solid fa-user-tag",
        "sipariş listenizdeki müşterilerden geldi",
        Lifetime: TimeSpan.FromDays(7),
        RepeatSilence: TimeSpan.Zero,
        [],
        CustomerList: new("Müşteri listesi",
            "Listedeki müşteriden bundan sonra gelen siparişlerde haber verilir. Ad ve not yalnız uyarıda görünür; müşteri telefonundan ya da e-postasından tanınır."));

    public SmartAlertDecision Evaluate(SmartAlertOrderChange change, SmartAlertAutomationState automation)
    {
        var order = change.After;
        if (order.StatusCode is SmartAlertCodes.OrderStatuses.Shipped or SmartAlertCodes.OrderStatuses.Cancelled)
            return SmartAlertDecision.Resolve;
        if (order.OrderDate < change.Now - MaxAge || automation.Customers.Match(change.Phones, change.Emails) is not { } customer)
            return SmartAlertDecision.None;

        var detail = $"Sipariş no: {order.OrderNumber} · {SmartAlertText.DateTime(order.OrderDate)} · Tutar {SmartAlertText.Money(change.Total, change.CurrencyCode)}.";
        if (!string.IsNullOrWhiteSpace(customer.Note))
            detail += $" Not: {customer.Note.Trim()}";
        return SmartAlertDecision.Open(change.Finding(customer.FullName, detail));
    }
}

/// <summary>Sipariş uyarılarının ortak metinleri.</summary>
internal static class SmartAlertOrderText
{
    /// <summary>Ayrıntıda adı yazılan en fazla ürün.</summary>
    private const int MaxProductNames = 2;

    /// <summary>Ayrıntıda ürün adının en fazla uzunluğu.</summary>
    private const int MaxProductNameLength = 50;

    public static string Title(string orderNumber) => $"Sipariş {orderNumber}".TrimEnd();

    /// <summary>"Ürün: A" / "Ürünler: A, B ve 2 ürün daha"; satırında ürün adı olmayan siparişte null.</summary>
    public static string? Products(IEnumerable<string?> names)
    {
        var distinct = names.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinct.Count == 0)
            return null;

        var shown = string.Join(", ", distinct.Take(MaxProductNames).Select(n => SmartAlertText.Shorten(n, MaxProductNameLength)));
        var rest = distinct.Count - MaxProductNames;
        return distinct.Count == 1
            ? $"Ürün: {shown}"
            : rest > 0 ? $"Ürünler: {shown} ve {SmartAlertText.Count(rest)} ürün daha" : $"Ürünler: {shown}";
    }
}
