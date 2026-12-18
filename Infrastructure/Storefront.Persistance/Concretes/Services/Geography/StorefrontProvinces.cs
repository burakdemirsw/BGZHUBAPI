using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Geography;

/// <summary>İl: kodu ("TR.34"; AddressDistricts.CityCode ve WMS'in il koduyla aynı biçim) ve resmî adı.</summary>
internal sealed record StorefrontProvince(string Code, string Name);

/// <summary>
/// Türkiye'nin illeri. WMS'in il tablosunda il dışı kayıtlar ve eski adlar ("Afyon") bulunduğu için ad tablodan okunmaz;
/// kod plaka numarasıdır.
/// </summary>
internal static class StorefrontProvinces
{
    /// <summary>Plaka sırasıyla (1 - 81).</summary>
    private static readonly string[] Names =
    [
        "Adana", "Adıyaman", "Afyonkarahisar", "Ağrı", "Amasya", "Ankara", "Antalya", "Artvin", "Aydın",
        "Balıkesir", "Bilecik", "Bingöl", "Bitlis", "Bolu", "Burdur", "Bursa", "Çanakkale", "Çankırı", "Çorum",
        "Denizli", "Diyarbakır", "Edirne", "Elazığ", "Erzincan", "Erzurum", "Eskişehir", "Gaziantep", "Giresun",
        "Gümüşhane", "Hakkari", "Hatay", "Isparta", "Mersin", "İstanbul", "İzmir", "Kars", "Kastamonu", "Kayseri",
        "Kırklareli", "Kırşehir", "Kocaeli", "Konya", "Kütahya", "Malatya", "Manisa", "Kahramanmaraş", "Mardin",
        "Muğla", "Muş", "Nevşehir", "Niğde", "Ordu", "Rize", "Sakarya", "Samsun", "Siirt", "Sinop", "Sivas",
        "Tekirdağ", "Tokat", "Trabzon", "Tunceli", "Şanlıurfa", "Uşak", "Van", "Yozgat", "Zonguldak", "Aksaray",
        "Bayburt", "Karaman", "Kırıkkale", "Batman", "Şırnak", "Bartın", "Ardahan", "Iğdır", "Yalova", "Karabük",
        "Kilis", "Osmaniye", "Düzce",
    ];

    /// <summary>Resmî adı değişen illerin hâlâ yazılan adı.</summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["afyon"] = "afyonkarahisar",
    };

    private static readonly Dictionary<string, StorefrontProvince> ByKey = Names
        .Select((name, index) => new StorefrontProvince($"TR.{(index + 1).ToString("00", CultureInfo.InvariantCulture)}", name))
        .ToDictionary(p => StorefrontSearchText.Normalize(p.Name), StringComparer.Ordinal);

    /// <summary>İli adıyla bulur (büyük / küçük harf ve Türkçe karakter farkı önemsiz); yoksa null.</summary>
    public static StorefrontProvince? Find(string? name)
    {
        var key = StorefrontSearchText.Normalize(name);
        return ByKey.GetValueOrDefault(Aliases.GetValueOrDefault(key, key));
    }
}
