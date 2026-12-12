using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Pazaryeri ek tool setlerinin (MarketplaceToolRouter.*Extra.cs) ortak yardımcıları.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const int ExtraCustomerOrderNumberLimit = 10;

    /// <summary>
    /// Yalnız gün verilen bitiş tarihini (saat 00:00) günün sonuna taşır; "12 Aralık'a kadar" o günü de kapsar.
    /// </summary>
    private static DateTime? ExtraInclusiveEnd(DateTime? endDate) =>
        endDate is { TimeOfDay.Ticks: 0 } value ? value.AddDays(1).AddSeconds(-1) : endDate;

    private static int ExtraClampPageSize(int requested, int defaultSize, int maxSize) =>
        requested <= 0 ? defaultSize : Math.Min(requested, maxSize);

    /// <summary>
    /// Siparişlerden türetilen müşteri aramasının (Trendyol, Hepsiburada, Beymen, Boyner) tool parametreleri.
    /// </summary>
    private static Dictionary<string, OpenAiPropertyDefinition> BuildExtraCustomerProperties(bool supportsIdAndEmail, int defaultDays)
    {
        var properties = new Dictionary<string, OpenAiPropertyDefinition>();

        if (supportsIdAndEmail)
        {
            properties["customerId"] = new() { Type = "string", Description = "Pazaryerindeki müşteri ID'si." };
            properties["email"] = new() { Type = "string", Description = "Müşteri e-posta adresi." };
        }

        properties["name"] = new() { Type = "string", Description = "Müşteri adı soyadı (aksan / büyük-küçük harf duyarsız)." };
        properties["phone"] = new() { Type = "string", Description = "Telefon numarası (son 10 hane karşılaştırılır)." };
        properties["startDate"] = new() { Type = "string", Format = "date-time", Description = $"Taranacak sipariş tarihi başlangıcı. Boşsa son {defaultDays} gün." };
        properties["endDate"] = new() { Type = "string", Format = "date-time", Description = "Taranacak sipariş tarihi bitişi. Boşsa şimdi." };
        properties["maxRequests"] = new() { Type = "integer", Description = "Pazaryerine atılacak en fazla istek (varsayılan 10, en fazla 40). Geniş aralıkta artır." };

        return properties;
    }

    /// <summary>
    /// Müşteri arama sonucunu modele kısa haliyle verir: sipariş numaraları sınırlanır, adresten yalnız şehir / ilçe kalır.
    /// </summary>
    private static object CompactExtraCustomers(MarketplaceCustomerResponse response) => new
    {
        provider = response.Provider,
        startDate = response.StartDate,
        endDate = response.EndDate,
        scannedOrderCount = response.ScannedOrderCount,
        isTruncated = response.IsTruncated,
        customers = response.Customers.Select(customer => new
        {
            customerId = customer.CustomerId,
            fullName = customer.FullName,
            email = customer.Email,
            phone = customer.Phone,
            orderCount = customer.OrderCount,
            totalAmount = customer.TotalAmount,
            currency = customer.CurrencyCode,
            firstOrderDate = customer.FirstOrderDate,
            lastOrderDate = customer.LastOrderDate,
            city = customer.LastAddress?.City,
            district = customer.LastAddress?.District,
            orderNumbers = customer.OrderNumbers.Take(ExtraCustomerOrderNumberLimit).ToList()
        }).ToList()
    };

    private const string ExtraCustomerToolDescription =
        "müşterisini sipariş geçmişinden bulur: sipariş adedi, toplam tutar, ilk / son sipariş tarihi, sipariş numaraları, şehir. "
        + "\"Ayşe Yılmaz kaç kez sipariş verdi\", \"bu telefonla gelen siparişler\" gibi sorularda kullan. Pazaryerinde müşteri listesi "
        + "olmadığından siparişler taranır; en az bir filtre zorunludur. isTruncated=true ise aralığı daralt veya maxRequests'i artır.";
}
