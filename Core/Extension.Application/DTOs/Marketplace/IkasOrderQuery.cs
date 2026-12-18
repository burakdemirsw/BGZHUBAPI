using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İkas sipariş select sorgu parametreleri.
/// </summary>
public sealed record IkasOrderQuery(
    string? OrderNumber = null,
    string? CustomerEmail = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 1,
    int Limit = 50,
    IReadOnlyList<string>? OrderPackageStatuses = null,
    IReadOnlyList<string>? OrderPaymentStatuses = null,
    IReadOnlyList<string>? OrderStatuses = null,
    string? OrderId = null,
    IReadOnlyList<string>? PaymentMethodTypes = null,
    IReadOnlyList<string>? ShippingMethods = null,
    string? Search = null,
    string? InvoiceStatus = null,
    IReadOnlyList<string>? OrderIds = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? OrderTagIds = null);

/// <summary>
/// Sipariş listesinin fatura süzgeci (<see cref="IkasOrderQuery.InvoiceStatus"/>). ikas faturasız siparişi süzemez
/// (<c>invoicesStoreAppId: { eq: null }</c> hiçbir şey süzmez, faturayı kesen uygulamaların listesi de alınamaz): süzgeç verilince
/// dönem yalnız kimlik ve fatura bilgisiyle taranır, sayfanın siparişleri kimlikleriyle okunur.
/// </summary>
public static class IkasInvoiceStatuses
{
    /// <summary>Faturası kesilmiş (siparişe fatura eklenmiş) siparişler.</summary>
    public const string Invoiced = "invoiced";

    /// <summary>Faturası kesilmemiş açık siparişler: taslak, iptal, tamamı iade, ödemesi başarısız ya da iade edilmiş olanlar hariç.</summary>
    public const string NotInvoiced = "notInvoiced";

    public static readonly string[] All = [Invoiced, NotInvoiced];

    /// <summary>Bilinen değerin yazımı (büyük / küçük harf duyarsız); tanınmıyorsa <c>null</c> (süzgeç yok).</summary>
    public static string? Normalize(string? value)
        => Array.Find(All, status => string.Equals(status, value?.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// İkas tekil sipariş sorgusu (sipariş numarası bazlı).
/// </summary>
public sealed record IkasOrderNumberQuery(string? OrderNumber = null);
