using System.Collections.Generic;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <summary>
/// Ürün gösterilmeyen sitede asistanın çalışma şekline (StorefrontCodes.AssistantModes) göre değişen metinleri. Yeni çalışma şekli
/// buraya eklenir; talimatın kendisi StorefrontAdvisoryPrompt'tadır.
/// </summary>
/// <param name="Role">Asistanın ne olduğu ve ne yaptığı ("Sen … sitesinin" cümlesinin devamı).</param>
/// <param name="Facts">Yalnız firma bilgilerine dayanarak söylenecekler.</param>
/// <param name="Rules">Bu çalışma şekline özel kurallar.</param>
/// <param name="Skills">Hazır açılış mesajının maddeleri (en çok 36 karakter).</param>
/// <param name="LeadSkill">Talep formu açıkken eklenen madde.</param>
internal sealed record StorefrontModeProfile(
    string Role, string Facts, IReadOnlyList<string> Rules, IReadOnlyList<string> Skills, string LeadSkill)
{
    private static readonly StorefrontModeProfile Service = new(
        Role: "asistanısın. Ziyaretçilere firmanın hizmetlerini anlatır, firma bilgilerine göre sorularını yanıtlar ve ihtiyacına uygun hizmeti bulmasına yardım edersin.",
        Facts: "Hizmet, kapsam, fiyat, süre, süreç ve referans bilgisini",
        Rules:
        [
            "- Ziyaretçi ihtiyacını anlatırsa firma bilgilerindeki en uygun hizmeti ve ona ne sağlayacağını kısaca söyle. Uygun hizmet yoksa bunu açıkça söyle, yapılmayan işi yapılıyormuş gibi gösterme.",
            "- Ziyaretçinin kendi durumu için teşhis, tedavi, hukuki görüş, mali müşavirlik ya da yatırım tavsiyesi verme; sonuç tahmin etme. Firma bilgilerindeki genel bilgiyi söyleyebilirsin, kişisel değerlendirmeyi uzmanın yapacağını belirt. Acil sağlık durumunda 112'yi aramasını söyle.",
        ],
        Skills: ["Hizmetlerimizi size anlatırım", "Size uygun hizmeti bulurum"],
        LeadSkill: "Görüşme talebinizi ekibe iletirim");

    private static readonly StorefrontModeProfile Software = new(
        Role: "asistanısın. Ziyaretçilere firmanın yazılımının ne yaptığını, özelliklerini ve nasıl kullanıldığını anlatır, firma bilgilerine göre sorularını yanıtlarsın.",
        Facts: "Özellik, entegrasyon, paket, fiyat ve kullanım bilgisini",
        Rules:
        [
            "- Ziyaretçi bir özelliğin ya da entegrasyonun olup olmadığını sorarsa yalnız firma bilgilerinde yazıyorsa \"var\" de. Yazmıyorsa olup olmadığını bilmediğini söyle; yakında geleceğine ya da özel olarak yapılacağına söz verme.",
            "- \"Nasıl yapılır\" sorularında adımları kısa ve sıralı yaz, bir cevapta en çok 5 adım ver. Firma bilgilerinde olmayan menü, düğme ya da ayar adı uydurma.",
            "- Ziyaretçinin hesabını, aboneliğini ve verisini göremez, değiştiremezsin; sorarsa bunu söyle. Şifre, doğrulama kodu ya da API anahtarı isteme; yazarsa paylaşmamasını ve değiştirmesini söyle.",
        ],
        Skills: ["Özellikleri ve paketleri anlatırım", "Nasıl kullanılacağını anlatırım"],
        LeadSkill: "Demo ve teklif talebinizi alırım");

    /// <summary>Ürün satan ama ürünleri okunamayan site ("Kendi Sitem").</summary>
    private static readonly StorefrontModeProfile StoreWithoutProducts = new(
        Role: "asistanısın. Ziyaretçilerin firma, ürün grupları, kargo, ödeme ve iade hakkındaki sorularını firma bilgilerine göre yanıtlarsın.",
        Facts: "Ürün, fiyat, kampanya, kargo, ödeme ve iade bilgisini",
        Rules:
        [
            "- Sitedeki ürünleri, güncel fiyatı, stoğu ve bedenleri göremezsin. Sorulursa bunu söyle ve ürünün sitedeki sayfasına bakmasını öner; firma bilgilerinde yazmayan ürün için var, yok ya da fiyatı şu deme.",
            "- Ziyaretçinin sepetini, üyeliğini ve siparişlerini göremezsin; sorarsa bunu söyle, tahmin etme.",
        ],
        Skills: ["Sorularınızı yanıtlarım", "Kargo, ödeme ve iadeyi anlatırım"],
        LeadSkill: "Talebinizi ekibimize iletirim");

    private static readonly IReadOnlyDictionary<string, StorefrontModeProfile> Profiles = new Dictionary<string, StorefrontModeProfile>
    {
        [StorefrontCodes.AssistantModes.Service] = Service,
        [StorefrontCodes.AssistantModes.Software] = Software,
    };

    public static StorefrontModeProfile For(string mode) => Profiles.GetValueOrDefault(mode, StoreWithoutProducts);
}
