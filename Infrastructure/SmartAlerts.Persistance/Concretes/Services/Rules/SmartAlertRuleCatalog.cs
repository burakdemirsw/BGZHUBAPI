using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Constants;

namespace SmartAlerts.Persistance.Concretes.Services.Rules;

/// <summary>
/// Uyarı durumlarının tanımları: ekrandaki adı, açıklaması, değiştirilebilen sınırları ve varsayılanları. Sırası ekrandaki
/// ve bildirim ayarlarındaki sıradır.
/// </summary>
internal static class SmartAlertRuleCatalog
{
    /// <summary>Sınırların anahtarları (dbo.SmartAlertRuleValues.ParameterKey).</summary>
    internal static class Keys
    {
        public const string Days = "days";
        public const string MinSales = "minSales";
        public const string DaysLeft = "daysLeft";
        public const string Hours = "hours";
        public const string MinOrders = "minOrders";
        public const string Percent = "percent";
        public const string MinReturns = "minReturns";
    }

    /// <summary>Bir uyarı için elle seçilebilen en fazla ürün.</summary>
    internal const int MaxSelectedProducts = 500;

    /// <summary>Kara listedeki en fazla müşteri.</summary>
    internal const int MaxBlacklistCustomers = 1000;

    private static readonly SmartAlertProductSelectionDefinition BestSellerSelection = new(
        new("Çok satanlar ve eklediklerim",
            "Çok satan ürünler kendiliğinden bulunur. Eklediğiniz ürünler, az satılsa da izlenir."),
        new("Yalnız eklediklerim", "Yalnız eklediğiniz ürünler izlenir; \"En az satış\" sınırına bakılmaz."),
        AddsToDefault: true);

    private static readonly SmartAlertProductSelectionDefinition AllProductsSelection = new(
        new("Bütün ürünler", "Sitenizdeki her ürün izlenir."),
        new("Yalnız seçtiğim ürünler", "Uyarı yalnız seçtiğiniz ürünler için gelir."),
        AddsToDefault: false);

    /// <summary>Siparişe bakan uyarıda ürün seçimi: sipariş, satırlarından biri seçilen ürünse izlenir.</summary>
    private static readonly SmartAlertProductSelectionDefinition OrderProductsSelection = new(
        new("Bütün siparişler", "Her siparişin kargoya verme süresi izlenir."),
        new("Seçtiğim ürünleri içeren siparişler",
            "Uyarı yalnız seçtiğiniz ürünlerden birini içeren siparişler için gelir. Pazaryeri siparişindeki ürün, sitenizdeki ürünle "
            + "barkodundan ya da stok kodundan tanınır; yeni gelen sipariş bir saate kadar geç tanınabilir."),
        AddsToDefault: false);

    /// <summary>Geriye bakılan en uzun süre (gün); siparişler bundan biraz uzun saklanır.</summary>
    internal const int MaxDays = 60;

    public static IReadOnlyList<SmartAlertRuleDefinition> All { get; } =
    [
        new(SmartAlertCodes.Rules.BestSellerOut,
            "Çok satan ürün tükendi",
            "Çok satan bir ürünün stoğu sitenizde sıfıra indiğinde haber verir. Satış, izlenen bütün kanallardan sayılır; ürünü elle de ekleyebilirsiniz.",
            "fa-solid fa-box-open",
            SmartAlertRequirement.Products,
            TimeSpan.FromHours(24),
            [
                new(Keys.Days, "Satışa bakılan süre", "gün", "Ürünün satışı son bu kadar günde sayılır.", 30, 7, MaxDays),
                new(Keys.MinSales, "En az satış", "adet", "Bu sürede en az bu kadar satılan ürün \"çok satan\" sayılır.", 10, 1, 10000)
            ],
            BestSellerSelection),
        new(SmartAlertCodes.Rules.BestSellerLow,
            "Çok satan ürün bitmek üzere",
            "Çok satan bir ürünün stoğu, bugünkü satış hızıyla birkaç gün içinde bitecekse haber verir. Ürünü elle de ekleyebilirsiniz.",
            "fa-solid fa-hourglass-half",
            SmartAlertRequirement.Products,
            TimeSpan.FromHours(72),
            [
                new(Keys.DaysLeft, "Kaç günlük stok kalınca", "gün", "Stok bu kadar güne yetmiyorsa uyarı gelir.", 7, 1, 30),
                new(Keys.Days, "Satış hızına bakılan süre", "gün", "Günlük ortalama satış son bu kadar günden hesaplanır.", 14, 7, MaxDays),
                new(Keys.MinSales, "En az satış", "adet", "Bu sürede daha az satılan ürün, siz eklemediyseniz izlenmez.", 10, 1, 10000)
            ],
            BestSellerSelection),
        new(SmartAlertCodes.Rules.ShipDeadline,
            "Kargoya verme süresi doluyor",
            "Pazaryerindeki siparişlerin kargoya verilmesi gereken son saat yaklaştığında haber verir. Her kanal için tek uyarı gelir; isterseniz yalnız seçtiğiniz ürünleri içeren siparişler izlenir.",
            "fa-solid fa-truck-fast",
            SmartAlertRequirement.ShipDeadline,
            TimeSpan.FromHours(2),
            [
                new(Keys.Hours, "Kaç saat kala", "saat", "Son saate bu kadar kala uyarı gelir; süresi geçen siparişler de yazılır.", 4, 1, 48)
            ],
            OrderProductsSelection),
        new(SmartAlertCodes.Rules.OrderFlowStopped,
            "Sipariş akışı durdu",
            "Bir kanaldan, normalde sipariş gelen saatlerde hiç sipariş gelmediğinde haber verir. Siparişler hiç okunamadığında da gelir.",
            "fa-solid fa-plug-circle-exclamation",
            SmartAlertRequirement.Orders,
            TimeSpan.FromHours(6),
            [
                new(Keys.Hours, "Kaç saat sipariş gelmezse", "saat", "Bu kadar saat hiç sipariş gelmezse uyarı gelir.", 5, 1, 48),
                new(Keys.MinOrders, "Bu sürede normalde en az", "sipariş",
                    "Kanalda aynı saatlerde ortalama bu kadar sipariş gelmiyorsa uyarı verilmez; gece saatleri ve az siparişli kanallar böyle elenir.", 8, 2, 1000)
            ]),
        new(SmartAlertCodes.Rules.PriceDrop,
            "Fiyat hatası olabilir",
            "Sitenizdeki bir ürünün fiyatı birden çok düştüğünde haber verir; yanlış girilen fiyatı satıştan önce yakalarsınız.",
            "fa-solid fa-tag",
            SmartAlertRequirement.Products,
            TimeSpan.FromHours(24),
            [
                new(Keys.Percent, "Düşüş oranı", "%", "Fiyat birkaç gün içinde en az bu oranda düşerse uyarı gelir.", 50, 10, 99)
            ],
            AllProductsSelection),
        new(SmartAlertCodes.Rules.ReturnRate,
            "Bir ürünün iadesi arttı",
            "Bir ürünün iadeleri satışına göre çok olduğunda haber verir ve en sık yazılan iade nedenini gösterir.",
            "fa-solid fa-rotate-left",
            SmartAlertRequirement.Returns,
            TimeSpan.FromHours(72),
            [
                new(Keys.Percent, "İade oranı", "%", "İade edilen adet, satılan adedin en az bu kadarıysa uyarı gelir.", 30, 5, 100),
                new(Keys.MinReturns, "En az iade", "adet", "Daha az iadesi olan ürün için uyarı gelmez.", 5, 2, 1000),
                new(Keys.Days, "Bakılan süre", "gün", "Satış ve iade son bu kadar günden sayılır.", 30, 7, MaxDays)
            ],
            AllProductsSelection),
        new(SmartAlertCodes.Rules.BlacklistOrder,
            "Kara listedeki müşteriden sipariş",
            "Kara listenize eklediğiniz bir müşteriden sipariş gelince, siz kargoya vermeden önce haber verir. Müşteri siparişteki telefonundan ya da e-postasından tanınır.",
            "fa-solid fa-user-slash",
            SmartAlertRequirement.Orders,
            TimeSpan.FromDays(7),
            [],
            CustomerList: new("Kara liste",
                "Eklediğiniz müşterinin bundan sonra gelen siparişlerinde uyarı gelir. Trendyol gibi telefon ve e-postayı gizleyen pazaryerlerinde müşteri çoğu zaman tanınamaz."))
    ];

    private static readonly Dictionary<string, SmartAlertRuleDefinition> ByCode = All.ToDictionary(r => r.Code);

    public static SmartAlertRuleDefinition? Find(string? code) => code is null ? null : ByCode.GetValueOrDefault(code);
}
