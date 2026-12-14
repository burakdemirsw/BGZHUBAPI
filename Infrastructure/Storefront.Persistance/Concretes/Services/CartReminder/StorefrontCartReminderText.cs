using System.Collections.Generic;
using System.Linq;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.CartReminder;

/// <summary>Sepet hatırlatma SMS'inin metni ve bağlantısı.</summary>
internal static class StorefrontCartReminderText
{
    /// <summary>Bağlantının sorgu adı; widget.js aynı adı okur (CART_PARAM).</summary>
    public const string QueryName = "bgz_cart";

    public static string Build(StorefrontWidget widget, IReadOnlyList<StorefrontCartLine> lines, string link)
    {
        var name = StorefrontProductAlertRules.SmsProductName(lines[0].ProductName);
        var others = lines.Select(l => l.ExternalProductId).Distinct().Count() - 1;
        var products = others > 0 ? $"{name} ve {others} ürün daha" : name;
        return $"{StorefrontProductAlertRules.SiteName(widget)}: Sepetinizdeki {products} sizi bekliyor. Kaldığınız yerden devam edin: {link} "
            + "Hatırlatma istemiyorsanız aynı bağlantıdan kapatabilirsiniz.";
    }

    /// <summary>
    /// Ziyaretçinin alışveriş yaptığı adres (Origin) kullanılır: "www" olmadan yazılan adres siteye göre sorguyu
    /// düşürebilir. Panelden denenen sohbette sitenin ilk alan adına gidilir.
    /// </summary>
    public static string Link(StorefrontWidget widget, string? origin, string code)
    {
        var site = StorefrontDomainRules.IsOriginAllowed(origin, widget.AllowedDomains, [])
            ? origin!.Trim().TrimEnd('/')
            : "https://" + StorefrontDomainRules.Split(widget.AllowedDomains).FirstOrDefault();
        return $"{site}/?{QueryName}={code}";
    }
}
