using System.Collections.Generic;
using Ai.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Delivery;

/// <summary>
/// Asistanın "Ne Zaman Gelir?" aracı: müşteri sohbette sorunca bugün verilen siparişin tahmini teslimini sunucu hesaplar, model
/// tarih üretmez. Ürün verilirse tahmin ürünün "Sepete ekle" kartıyla, il bilinmiyorsa il formuyla gösterilir. Mağaza aracı
/// açtıysa verilir; ürün sayfasındaki düğme ayrı ayardır.
/// </summary>
internal static class StorefrontDeliveryEstimateTool
{
    public const string Name = "estimate_delivery_date";

    /// <summary>Asistanın talimatındaki kural.</summary>
    public const string Rule =
        $"- Ziyaretçi henüz vermediği bir siparişin ya da bir ürünün ne zaman elinde olacağını, kaç günde geleceğini, ne zaman kargoya verileceğini sorarsa {Name} kullan; tarihi ya da gün sayısını kendin hesaplama, mağaza bilgilerindeki kargo süresinden de hesaplama. "
        + "Ürün belli ise (sohbette konuşulan ya da ziyaretçinin sayfasında olduğu ürün) product_id'sini ver. İlini yazdıysa ya da sohbette teslimat ili geçtiyse (\"Teslimat ilim: …\") city ver; ilçe ya da semt yazdıysa ilini ver. "
        + "Ürün belliyse ve il bilinmiyorsa aracı il olmadan çağır: ziyaretçiye il seçme kartı gösterilir. Ürün de il de belli değilse hangi ile gönderileceğini sor. "
        + "Tarihler bugün verilen sipariş için tahmindir: \"tahmini\" de, kesin söz verme. Kart gösterildiyse tarihi tek cümleyle söyle, karttakileri sıralama. "
        + "Ziyaretçi verdiği siparişin ne zaman geleceğini soruyorsa bu aracı kullanma; sipariş durumu kuralına göre davran.";

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Bugün verilen siparişin ziyaretçinin iline tahmini teslim tarihini (en erken ve en geç gün) mağazanın kargo sürelerinden hesaplar; hafta sonu ve tatiller sayılmaz. Ürün verilirse tahmin ürünün \"Sepete ekle\" kartıyla gösterilir; ürün verilip il verilmezse il seçme kartı gösterilir.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["product_id"] = new() { Type = "string", Description = "Teslim tarihi sorulan ürünün product_id değeri; ürün belli değilse verme." },
                ["city"] = new() { Type = "string", Description = "Teslimat ili (81 ilden biri, örn. \"İzmir\"). Bilinmiyorsa verme." },
            },
        },
    };
}
