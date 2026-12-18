using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Constants;

namespace SmartAlerts.Persistance.Concretes.Services.Triggers;

/// <summary>
/// Otomasyonların konuları ve olayları. Yeni olay = <see cref="ISmartAlertStockTrigger"/>, <see cref="ISmartAlertProductTrigger"/> ya da <see cref="ISmartAlertOrderTrigger"/>
/// sınıfı + <see cref="All"/>'a kayıt; ekran, sihirbaz, bildirim tipi ve uyarı listesi onu kendiliğinden gösterir. Sıra ekrandaki
/// sıradır.
/// </summary>
internal static class SmartAlertTriggerCatalog
{
    /// <summary>Sınırların anahtarları (dbo.SmartAlertAutomationValues.ParameterKey).</summary>
    internal static class Keys
    {
        public const string Threshold = "threshold";
        public const string MinAdded = "minAdded";
        public const string Percent = "percent";
        public const string MaxPrice = "maxPrice";
        public const string MinTotal = "minTotal";
    }

    /// <summary>Şirketin kurabileceği en fazla otomasyon.</summary>
    internal const int MaxAutomations = 50;

    /// <summary>Bir otomasyon için elle seçilebilen en fazla ürün.</summary>
    internal const int MaxSelectedProducts = 500;

    /// <summary>Bir otomasyonun müşteri listesindeki en fazla kişi.</summary>
    internal const int MaxCustomers = 1000;

    /// <summary>
    /// Bitiş tarihi başlangıçtan en çok bu kadar gün sonra olabilir; başlangıç ve bitiş zorunludur (kullanıcı kararı, 2026-12-18).
    /// </summary>
    internal const int MaxScheduleDays = 30;

    internal static readonly SmartAlertProductSelectionDefinition AllProducts = new(
        new("Bütün ürünler", "Sitenizdeki her ürün izlenir."),
        new("Ürün grubu", "Yalnız seçtiğiniz gruptaki ürünler izlenir (örn. Çok Satanlar)."),
        new("Yalnız seçtiğim ürünler", "Ürünleri tek tek seçersiniz, yalnız onlar izlenir."));

    /// <summary>Siparişe bakan olayda ürün seçimi: sipariş, satırlarından biri seçilen ürünse izlenir.</summary>
    internal static readonly SmartAlertProductSelectionDefinition OrderProducts = new(
        new("Bütün siparişler", "Her sipariş için haber verilir."),
        new("Ürün grubumdaki ürünleri içeren siparişler", "Yalnız seçtiğiniz gruptaki ürünlerden birini içeren siparişler için haber verilir (örn. Çok Satanlar)."),
        new("Seçtiğim ürünleri içeren siparişler", "Yalnız seçtiğiniz ürünlerden birini içeren siparişler için haber verilir."));

    public static IReadOnlyList<SmartAlertSubjectDefinition> Subjects { get; } =
    [
        new(SmartAlertCodes.Subjects.Product, "Ürün", "Stok ve fiyat değişiklikleri", "fa-solid fa-box"),
        new(SmartAlertCodes.Subjects.Order, "Sipariş", "Yeni ve iptal edilen siparişler", "fa-solid fa-cart-shopping"),
        new(SmartAlertCodes.Subjects.Customer, "Müşteri", "Belirlediğiniz müşterilerin siparişleri", "fa-solid fa-user")
    ];

    public static IReadOnlyList<ISmartAlertTrigger> All { get; } =
    [
        new StockBelowTrigger(),
        new StockOutTrigger(),
        new StockAddedTrigger(),
        new BackInStockTrigger(),
        new PriceDropTrigger(),
        new ZeroPriceTrigger(),
        new OrderCreatedTrigger(),
        new OrderCancelledTrigger(),
        new ListedCustomerOrderTrigger()
    ];

    private static readonly Dictionary<string, ISmartAlertTrigger> ByCode = All.ToDictionary(t => t.Definition.Code);

    public static ISmartAlertTrigger? Find(string? code) => code is null ? null : ByCode.GetValueOrDefault(code);
}
