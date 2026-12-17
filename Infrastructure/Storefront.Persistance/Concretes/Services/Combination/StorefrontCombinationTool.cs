using System.Collections.Generic;
using Ai.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Combination;

/// <summary>
/// Asistanın kombin aracı: tanımı ve kuralı. Kombini model kurmaz, mağazanın sitesinde tanımladığı ürünler döner. Yalnız mağaza
/// ayarı açtıysa verilir.
/// </summary>
internal static class StorefrontCombinationTool
{
    public const string Name = "get_combination_products";

    /// <summary>
    /// Asistanın talimatındaki kural. canOrder: sepete ekleyene kombini "Sepetinize eklendi" kartı zaten önerir; sohbette sepet
    /// yoksa asistan ürünü beğenen ziyaretçiye kendisi bir kez önerir.
    /// </summary>
    public static string Rule(bool canOrder, string searchProductsTool, string showProductsTool) =>
        $"- Ziyaretçi bir ürünün kombinini, yanına ne giyebileceğini ya da neyle tamamlayabileceğini sorarsa {Name} kullan ve dönen ürünleri {showProductsTool} ile göster. "
        + "Ürün belli değilse önce hangi ürün olduğunu sor; sohbette tek bir ürün konuşuluyorsa ya da ziyaretçi bir ürünün sayfasındaysa o üründür. "
        + $"Araçtan gelmeyen ürüne mağazanın kombini deme. Sonuç yoksa notta yazana göre bunu kısaca söyle ve istersen {searchProductsTool} ile yanına gidebilecek bir ürün arayıp \"bununla da giyilebilir\" diye öner. "
        + (canOrder
            ? "Ürünü sepete ekleyene kombini kartta zaten önerilir: geçmişteki notta kombini önerildi yazıyorsa aynı kombini yeniden gösterme."
            : "Ziyaretçi bir ürünü beğendiğini ya da alacağını söylerse aracı sormadan kullanabilirsin: sonuç varsa kombinini bir cümleyle öner, yoksa kombinden söz etme. Aynı ürünün kombinini bir kez öner.");

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Mağazanın bir ürün için sitesinde tanımladığı kombindeki, stoktaki ürünleri getirir (birlikte giyilecek / kullanılacak ürünler).",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["product_id"] = new() { Type = "string", Description = "Kombini istenen ürünün product_id değeri." },
            },
            Required = ["product_id"],
        },
    };
}
