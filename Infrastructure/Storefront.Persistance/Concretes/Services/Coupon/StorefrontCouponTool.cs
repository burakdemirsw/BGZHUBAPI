using System.Collections.Generic;
using System.Text;
using Ai.Application.Services;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Coupon;

/// <summary>Asistanın kararsız ziyaretçiye kupon verme aracı: tanımı ve talimattaki kuralları.</summary>
internal static class StorefrontCouponTool
{
    public const string Name = "offer_coupon";

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Almaya karar veremeyen ziyaretçiye mağazanın izin verdiği indirim kuponunu kartla verir (sohbet başına bir kez). Kodu ve indirimi döner.",
        Parameters = new OpenAiFunctionParameters { Properties = new Dictionary<string, OpenAiPropertyDefinition>() },
    };

    public static void AppendRules(StringBuilder builder, StorefrontCouponState state, bool canOrder)
    {
        if (state.CanOffer)
        {
            builder.AppendLine($"- KUPON: Beğendiği ürünü almaya karar veremeyen ziyaretçiye (\"pahalı geldi\", \"emin olamadım\", \"düşüneyim\", \"sonra bakarım\") {Name} ile mağazanın kuponunu verebilirsin; önce sorusunu cevapla, sonra aracı çağır. Aynı cevapta \"fiyatı düşünce haber ver\" kartını gösterme.");
            builder.AppendLine("- Yalnız \"kupon / indirim var mı\" diye sorana, henüz bir ürüne bakmamış olana ya da almaya karar vermiş olana kupon verme ve verebileceğinden söz etme; indirim sözü veremeyeceğini söyle.");
        }

        if (state.OfferedCode is { } code)
        {
            builder.AppendLine($"- Bu ziyaretçiye {code} kuponu verildi ({state.OfferedText}). Sorarsa kodu söyleyebilirsin: {(canOrder ? "siparişini bu sohbetten verirse indirim sipariş özetinde kendiliğinden düşülür, siteden verirse" : "sitede")} ödeme adımında kodu girer. İndirimin tutarını hesaplama; kesin tutar sipariş özetindedir.");
        }
    }
}
