using System;
using System.Globalization;
using System.Linq;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <summary>Ürün haberlerinin (stok, fiyat) ortak kuralları: sınırlar, ziyaretçinin numarası ve SMS metninin parçaları.</summary>
internal static class StorefrontProductAlertRules
{
    /// <summary>Bir numaranın aynı mağazada aynı türden aynı anda bekleyebileceği en fazla haber.</summary>
    public const int MaxWaitingPerPhone = 10;
    public const int MaxProductNameLength = 300;
    private const int MaxSmsProductNameLength = 80;
    public static readonly TimeSpan WaitingPeriod = TimeSpan.FromDays(90);

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string? SessionPhone(StorefrontChatSession session)
        => StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone) ?? StorefrontContactRules.TryNormalizeMobile(session.VisitorPhone);

    public static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    /// <summary>SMS'in başında yazan site adı ("ornek.com").</summary>
    public static string SiteName(StorefrontWidget widget)
        => StorefrontDomainRules.Split(widget.AllowedDomains).FirstOrDefault() ?? widget.Title;

    /// <summary>Uzun ürün adı SMS'i büyütmesin diye kısaltılır.</summary>
    public static string SmsProductName(string name)
    {
        var trimmed = name.Trim();
        return trimmed.Length > MaxSmsProductNameLength ? trimmed[..(MaxSmsProductNameLength - 3)].TrimEnd() + "..." : trimmed;
    }

    /// <summary>"1.299,90 TL"</summary>
    public static string PriceText(decimal amount, string currencyCode)
        => $"{amount.ToString("N2", Turkish)} {(currencyCode is "TRY" or "" ? "TL" : currencyCode)}";
}
