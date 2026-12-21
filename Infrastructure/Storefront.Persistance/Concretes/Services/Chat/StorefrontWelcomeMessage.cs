using System.Collections.Generic;
using System.Linq;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <summary>
/// Asistanın bir mağazada ziyaretçi için yapabildikleri; hazır açılış mesajı bunlardan kurulur. HasOrderTrackingPage: sohbetin
/// başında sipariş takip düğmesi var (sipariş durumu sohbette gösterilemiyorsa asistan o sayfaya yönlendirir). CanReturnOrder:
/// iade ya da değişim talebi açılabiliyor; IsExchangeOnly: yalnız değişim. CanTryOn: giysinin ziyaretçide nasıl duracağını
/// tahmini görselle gösterebiliyor. CanAdviseSize: boy ve kiloya göre beden önerebiliyor ("Bedenimi Bul" açık).
/// </summary>
internal sealed record StorefrontWelcomeFeatures(
    bool CanOrder,
    bool CanSearchByPhoto,
    bool CanShowOrderStatus,
    bool CanCancelOrder,
    bool CanReturnOrder,
    bool HasOrderTrackingPage,
    bool CanAlertStock,
    bool CanAlertPrice,
    bool IsExchangeOnly = false,
    bool CanTryOn = false,
    bool CanAdviseSize = true,
    bool IsAlertSmsOnly = true);

/// <summary>
/// Mağaza açılış mesajı yazmadıysa sohbetin ilk mesajı: asistanın o mağazada yapabildiklerini sayar. Yalnız açık olan
/// özelliğin satırı yazılır; ziyaretçinin kullanacağı yeni bir özellik eklenince satırı buraya da eklenir. Metin widget'ta
/// satır sonlarıyla gösterilir; madde telefonda (375px) ikinci satıra taşmasın diye 36 karakteri geçmez.
/// </summary>
internal static class StorefrontWelcomeMessage
{
    private const string Intro = "Merhaba! Sizin için şunları yapabilirim:";
    private const string Outro = "Size nasıl yardımcı olabilirim?";
    private const string Bullet = "• ";

    public static string Build(StorefrontWelcomeFeatures features) => Build(Skills(features));

    /// <summary>Ürün gösterilmeyen sitenin mesajı: maddeler çalışma şekline göredir.</summary>
    public static string Build(StorefrontModeProfile profile, bool canCollectLead)
        => Build(canCollectLead ? profile.Skills.Append(profile.LeadSkill) : profile.Skills);

    private static string Build(IEnumerable<string> skills)
    {
        var lines = new List<string> { Intro };
        foreach (var skill in skills)
            lines.Add(Bullet + skill);

        lines.Add(string.Empty);
        lines.Add(Outro);
        return string.Join('\n', lines);
    }

    private static IEnumerable<string> Skills(StorefrontWelcomeFeatures features)
    {
        yield return "Ürün bulur, sorularınızı yanıtlarım";
        if (features.CanSearchByPhoto)
            yield return "Fotoğraftan ürün ararım";
        if (features.CanAdviseSize)
            yield return "Boy ve kilonuza göre beden öneririm";
        if (features.CanTryOn)
            yield return "Kıyafeti üzerinizde gösteririm";
        if (features.CanOrder)
            yield return "Siparişinizi buradan alırım";

        if (features.CanShowOrderStatus)
            yield return features switch
            {
                { CanCancelOrder: true, CanReturnOrder: true, IsExchangeOnly: true } => "Sipariş, iptal ve değişime bakarım",
                { CanCancelOrder: true, CanReturnOrder: true } => "Sipariş, iptal ve iadenize bakarım",
                { CanReturnOrder: true, IsExchangeOnly: true } => "Sipariş durumu ve değişime bakarım",
                { CanReturnOrder: true } => "Sipariş durumu ve iadenize bakarım",
                { CanCancelOrder: true } => "Sipariş durumu ve iptaline bakarım",
                _ => "Siparişinizin durumunu gösteririm",
            };
        else if (features.HasOrderTrackingPage)
            yield return "Sipariş takibine yönlendiririm";

        // Haber e-postayla da gidiyorsa yol yazılmaz ("e-postayla" satırı 36 karakteri geçer).
        if (features.CanAlertStock)
            yield return features.IsAlertSmsOnly ? "Ürün gelince SMS ile haber veririm" : "Ürün gelince size haber veririm";
        if (features.CanAlertPrice)
            yield return features.IsAlertSmsOnly ? "Fiyatı düşünce SMS ile haber veririm" : "Fiyatı düşünce size haber veririm";
    }
}
