using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Ai.Application.Services;
using Application.Helpers.SizeAdvice;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.TryOn;

/// <summary>
/// Asistanın tahmini görsel aracı: tanımı, kuralı ve argümanlarının okunması. Araç görseli üretmez, formu gösterir (form ziyaretçinin
/// fotoğrafını ister, sohbete gönderdiği son fotoğraf seçili gelir); görsel ziyaretçi formdaki düğmeye basınca hazırlanır (her görsel
/// ziyaretçinin onayıyla, günlük sınıra sayılarak üretilir). Yalnız mağaza özelliği açtıysa verilir.
/// </summary>
internal static class StorefrontTryOnTool
{
    public const string Name = "show_try_on_form";

    /// <summary>
    /// Asistanın talimatındaki kural. photoRequired: mağaza görseli yalnız ziyaretçinin fotoğrafında hazırlatıyor (ölçülere göre model
    /// üzerinde görsel yok).
    /// </summary>
    public static string Rule(bool photoRequired) =>
        $"- Ziyaretçi bir giysinin kendisinde nasıl duracağını görmek isterse (\"bende nasıl durur\", \"üzerimde göster\", \"tahmini görsel\") {Name} kullan; \"görsel oluşturamıyorum\" deme. "
        + "Ürün belli değilse önce hangi ürün olduğunu sor; sohbette tek bir ürün konuşuluyorsa ya da ziyaretçi bir ürünün sayfasındaysa o üründür. "
        + (photoRequired
            ? "Sohbette yazdığı bedeni araca ver, yeniden sorma. "
            : "Sohbette yazdığı boy, kilo, beden ve vücut yapısını araca ver, yeniden sorma; eksik bilgiyi form sorar. ")
        + "Görseli ziyaretçi formdaki \"Görseli oluştur\" düğmesine basınca sistem hazırlar ve bir dakika kadar sonra sohbete yazar: \"oluşturdum\" ya da \"hazırlıyorum\" deme, formu doldurup düğmeye basmasını söyle. "
        + "Form ziyaretçinin boydan bir fotoğrafını ister (sohbete gönderdiği son fotoğraf seçili gelir, formdan başka fotoğraf seçebilir): görsel fotoğrafında hazırlanır, yalnız bu giysi değişir (yüzü, bedeni, öteki kıyafetleri ve arka plan aynı kalır). "
        + (photoRequired
            ? "Fotoğrafsız görsel hazırlanmaz: boy ve kilo sorma, model üzerinde görsel önerme. Fotoğraf vermek istemezse beden önerisi sunabilirsin. "
            : "Fotoğraf vermek istemezse formda ölçülerine göre bir model üzerinde hazırlanmasını seçebilir. ")
        + "Görselin yapay zekâyla oluşturulan tahmini bir görsel olduğunu ve gerçek duruşun farklı olabileceğini belirt. "
        + "Yalnız sitedeki giysiler için kullan (ayakkabı, aksesuar ve çocuk ürünü olmaz); başka görsel isteklerini (resim çizme, fotoğrafı başka türlü düzenleme, logo vb.) nazikçe geri çevir.";

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Ziyaretçiye bir giysinin üzerinde nasıl duracağını gösteren tahmini görselin formunu gösterir: görsel ziyaretçinin formda seçtiği boydan fotoğrafında hazırlanır (yalnız giysi değişir); mağaza izin veriyorsa fotoğrafsız, boy ve kiloya göre bir model üzerinde de hazırlanabilir. Görsel, ziyaretçi formu gönderince hazırlanır.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["product_id"] = new() { Type = "string", Description = "Görseli istenen ürünün product_id değeri." },
                ["height_cm"] = new() { Type = "number", Description = "Ziyaretçinin boyu, santimetre (1.62 değil 162). Yazmadıysa verme." },
                ["weight_kg"] = new() { Type = "number", Description = "Ziyaretçinin kilosu. Yazmadıysa verme." },
                ["size"] = new() { Type = "string", Description = "Ziyaretçinin giymek istediği ya da önerilen beden (örn. M, 38). Belli değilse verme." },
                ["gender"] = new()
                {
                    Type = "string",
                    Description = "Ürünü giyecek kişi; yalnız ziyaretçi yazdıysa ya da üründen açıkça belliyse ver.",
                    Enum = [SizeGenders.Female, SizeGenders.Male],
                },
                ["body_shape"] = new()
                {
                    Type = "string",
                    Description = "Ziyaretçinin anlattığı vücut yapısı: balanced (orantılı), pear (basen / kalça geniş, üst ince), hourglass (bel ince, göğüs ve kalça dengeli), apple (karın ve bel dolgun), inverted (omuz ve göğüs geniş, kalça dar), rectangle (bel belirgin değil, düz). Yazmadıysa verme.",
                    Enum = [.. StorefrontCodes.BodyShapes.All],
                },
            },
            Required = ["product_id"],
        },
    };

    public static StorefrontTryOnInput ReadInput(JsonElement args) => new(
        ReadHeight(args),
        ReadNumber(args, "weight_kg"),
        ReadText(args, "size"),
        ReadText(args, "gender"),
        ReadText(args, "body_shape"));

    /// <summary>Model boyu metre yazarsa (1.62) santimetreye çevrilir.</summary>
    private static decimal? ReadHeight(JsonElement args)
        => ReadNumber(args, "height_cm") is { } height ? height < 3 ? height * 100 : height : null;

    /// <summary>0, modelin "bilinmiyor" yerine yazdığı değerdir.</summary>
    private static decimal? ReadNumber(JsonElement args, string name)
    {
        if (!args.TryGetProperty(name, out var value))
            return null;

        decimal? number = value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDecimal(out var parsed) => parsed,
            JsonValueKind.String when decimal.TryParse(value.GetString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null,
        };
        return number > 0 ? number : null;
    }

    private static string? ReadText(JsonElement args, string name)
        => args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;
}
