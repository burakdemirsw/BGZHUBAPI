using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Ai.Application.Services;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <summary>Asistanın beden önerisi aracı: tanımı, kuralı ve argümanlarının okunması. Bedeni model değil sunucu hesaplar.</summary>
internal static class StorefrontSizeAdviceTool
{
    public const string Name = "recommend_size";

    /// <summary>Asistanın talimatındaki kural.</summary>
    public const string Rule =
        $"- Ziyaretçi kendisine hangi bedenin olacağını sorarsa ya da boyunu / kilosunu yazarsa {Name} kullan; bedeni kendin hesaplama, tahmin etme, \"beden öneremem\" deme. "
        + "Ürün belli değilse önce hangi ürün olduğunu sor (ürün adı ya da linki); sohbette tek bir ürün konuşuluyorsa ya da ziyaretçi bir ürünün sayfasındaysa o üründür. "
        + $"Sohbette yazdığı boy, kilo ve ölçüleri araca ver, yeniden sorma. Boy ya da kilo bilinmiyorsa da {Name} çağır: ziyaretçiye form gösterilir. "
        + "Araç öneri kartı gösterir: metinde yalnız önerilen bedeni ve kısa nedenini söyle, karttakileri sıralama, güven düzeyi düşükse kesin konuşma. "
        + "Mağaza bilgilerindeki beden kuralı araçla çelişirse aracın sonucunu kullan. Araç öneremiyorsa nedenini söyle.";

    public static readonly OpenAiTool Definition = new()
    {
        Name = Name,
        Description = "Ziyaretçinin boy, kilo ve varsa vücut ölçülerine göre bir ürün için beden önerir ve öneri kartını gösterir. Ürünün ölçülerini, kalıbını, esnekliğini ve manken bilgisini kendisi okur. Boy ve kilo yoksa formu gösterir.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["product_id"] = new() { Type = "string", Description = "Beden sorulan ürünün product_id değeri." },
                ["height_cm"] = new() { Type = "number", Description = "Ziyaretçinin boyu, santimetre (1.58 değil 158). Yazmadıysa verme." },
                ["weight_kg"] = new() { Type = "number", Description = "Ziyaretçinin kilosu. Yazmadıysa verme." },
                ["chest_cm"] = new() { Type = "number", Description = "Ziyaretçinin yazdığı göğüs çevresi (cm). Yazmadıysa verme." },
                ["waist_cm"] = new() { Type = "number", Description = "Ziyaretçinin yazdığı bel çevresi (cm). Yazmadıysa verme." },
                ["hip_cm"] = new() { Type = "number", Description = "Ziyaretçinin yazdığı basen çevresi (cm). Yazmadıysa verme." },
                ["gender"] = new()
                {
                    Type = "string",
                    Description = "Ürünü giyecek kişi; yalnız ziyaretçi yazdıysa ya da üründen açıkça belliyse ver.",
                    Enum = [StorefrontCodes.SizeGenders.Female, StorefrontCodes.SizeGenders.Male],
                },
                ["preference"] = new()
                {
                    Type = "string",
                    Description = "İstediği duruş: slim (bol olmasın, otursun), regular, loose (bol, rahat olsun). Yazmadıysa verme.",
                    Enum = [.. StorefrontCodes.SizePreferences.All],
                },
            },
            Required = ["product_id"],
        },
    };

    public static StorefrontSizeInput ReadInput(JsonElement args) => new(
        ReadHeight(args),
        ReadNumber(args, "weight_kg"),
        ReadNumber(args, "chest_cm"),
        ReadNumber(args, "waist_cm"),
        ReadNumber(args, "hip_cm"),
        ReadText(args, "gender"),
        ReadText(args, "preference"));

    /// <summary>Model boyu metre yazarsa (1.58) santimetreye çevrilir.</summary>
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
        => args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
