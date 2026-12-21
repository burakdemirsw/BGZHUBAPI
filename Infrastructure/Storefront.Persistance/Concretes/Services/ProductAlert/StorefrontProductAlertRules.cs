using System;
using System.Globalization;
using System.Linq;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;
using Channels = Storefront.Domain.Constants.StorefrontProductAlertChannels;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <summary>
/// Ürün haberlerinin (stok, fiyat) ortak kuralları: sınırlar, haberin nasıl gideceği (SMS / e-posta), ziyaretçinin numarası ya da
/// adresi ve mesajın parçaları.
/// </summary>
internal static class StorefrontProductAlertRules
{
    /// <summary>Bir numaranın / adresin aynı mağazada aynı türden aynı anda bekleyebileceği en fazla haber.</summary>
    public const int MaxWaitingPerPhone = 10;
    public const int MaxProductNameLength = 300;
    private const int MaxSmsProductNameLength = 80;
    public static readonly TimeSpan WaitingPeriod = TimeSpan.FromDays(90);

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string? SessionPhone(StorefrontChatSession session)
        => StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone) ?? StorefrontContactRules.TryNormalizeMobile(session.VisitorPhone);

    /// <summary>
    /// Ziyaretçiye sunulan yol: ayardaki, SMS terminali seçilmemişse SMS'siz. Hiçbiri yoksa (yalnız SMS ve terminal yok) null: haber
    /// isteği alınmaz.
    /// </summary>
    public static string? Channel(StorefrontWidget widget)
    {
        var canSms = Channels.AllowsSms(widget.ProductAlertChannel) && widget.StockAlertSmsCompanyExtensionId is not null;
        var canEmail = Channels.AllowsEmail(widget.ProductAlertChannel);
        return (canSms, canEmail) switch
        {
            (true, true) => Channels.Both,
            (true, false) => Channels.Sms,
            (false, true) => Channels.Email,
            _ => null,
        };
    }

    /// <summary>
    /// Haberin gideceği yer. Yalnız e-posta açıksa ya da ikisi açıkken adres yazıldıysa e-postadır; değilse numaradır: oturumdaki,
    /// yoksa yazılan. Geçersiz numara / adres hata fırlatır (STOREFRONT_116 / 117), yol yoksa STOREFRONT_154.
    /// </summary>
    public static StorefrontAlertContact ResolveContact(StorefrontWidget widget, StorefrontChatSession session, string? phone, string? email)
    {
        var channel = Channel(widget) ?? throw StorefrontErrors.StockAlertUnavailable;
        if (channel == Channels.Email || (channel == Channels.Both && !string.IsNullOrWhiteSpace(email)))
            return new StorefrontAlertContact(null, StorefrontContactRules.NormalizeEmail(email));
        return new StorefrontAlertContact(SessionPhone(session) ?? StorefrontContactRules.NormalizeMobile(phone), null);
    }

    /// <summary>Kartta yazan numara: SMS yolu açıksa oturumdaki; değilse boş (kart e-postayı sorar).</summary>
    public static string? CardPhone(StorefrontWidget widget, StorefrontChatSession? session)
        => session is not null && Channel(widget) is Channels.Sms or Channels.Both ? SessionPhone(session) : null;

    /// <summary>Kartın Channel alanı; özellik kapalıysa da kart çizilebilsin diye SMS.</summary>
    public static string CardChannel(StorefrontWidget widget) => Channel(widget) ?? Channels.Sms;

    /// <summary>Ziyaretçiye yazılan yol, istek kaydedilmeden önce: "SMS ile", "e-postayla", "SMS ya da e-postayla".</summary>
    public static string ChannelPhrase(StorefrontWidget widget) => CardChannel(widget) switch
    {
        Channels.Email => "e-postayla",
        Channels.Both => "SMS ya da e-postayla",
        _ => "SMS ile",
    };

    /// <summary>Kaydedilen isteğin yolu: "SMS ile" ya da "e-postayla".</summary>
    public static string ContactPhrase(StorefrontAlertContact contact) => contact.Email is null ? "SMS ile" : "e-postayla";

    /// <summary>"0532 *** ** 67"</summary>
    public static string? MaskPhone(string? phone) => phone is null ? null : StorefrontContactRules.MaskMobile(phone);

    /// <summary>"a***@ornek.com"</summary>
    public static string? MaskEmail(string? email) => email is null ? null : StorefrontMaskRules.Email(email);

    public static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    /// <summary>SMS'in ve e-postanın başında yazan site adı ("ornek.com").</summary>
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

/// <summary>Haberin gideceği yer: ikisinden yalnız biri doludur (numara 5XXXXXXXXX, adres küçük harf).</summary>
internal sealed record StorefrontAlertContact(string? Phone, string? Email);
