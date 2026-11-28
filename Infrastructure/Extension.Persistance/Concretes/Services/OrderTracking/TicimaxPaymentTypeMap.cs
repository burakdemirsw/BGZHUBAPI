using System.Collections.Generic;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Persistance.Concretes.Services.OrderTracking
{
    /// <summary>
    /// Ticimax ödeme tipi kodunun (<c>WebSiparisOdeme.OdemeTipi</c>) adı ve iade sınıfı.
    /// Ticimax ad sözlüğü vermediği için adlar dokümandaki listeden sabittir; yeni bir kod
    /// çıkarsa yalnızca buraya satır eklenir.
    ///
    /// Kapıda ödeme kartla yapılsa da (3) iade sınıfı hesaba iadedir: tutar kargo firmasının
    /// POS'undan çekildiği için mağaza karta iade yapamaz, müşteriden IBAN alınır.
    /// </summary>
    internal static class TicimaxPaymentTypeMap
    {
        private static readonly Dictionary<int, (string Name, string Code)> Types = new()
        {
            [0]  = ("Kredi Kartı",             OrderTrackingPaymentTypeCodes.CreditCard),
            [1]  = ("Havale",                  OrderTrackingPaymentTypeCodes.Bank),
            [2]  = ("Kapıda Ödeme (Nakit)",    OrderTrackingPaymentTypeCodes.Bank),
            [3]  = ("Kapıda Ödeme (Kredi Kartı)", OrderTrackingPaymentTypeCodes.Bank),
            [4]  = ("Mobil Ödeme",             OrderTrackingPaymentTypeCodes.CreditCard),
            [5]  = ("BKM Express",             OrderTrackingPaymentTypeCodes.CreditCard),
            [6]  = ("PayPal",                  OrderTrackingPaymentTypeCodes.CreditCard),
            [7]  = ("Cari",                    OrderTrackingPaymentTypeCodes.Bank),
            [8]  = ("Mail Order",              OrderTrackingPaymentTypeCodes.CreditCard),
            [9]  = ("iPara",                   OrderTrackingPaymentTypeCodes.CreditCard),
            [10] = ("Nakit",                   OrderTrackingPaymentTypeCodes.Bank),
            [11] = ("PayU OneClick",           OrderTrackingPaymentTypeCodes.CreditCard),
            [12] = ("Cari Kredi",              OrderTrackingPaymentTypeCodes.Bank),
            [13] = ("GarantiPay",              OrderTrackingPaymentTypeCodes.CreditCard),
            [14] = ("PayU BKM Express",        OrderTrackingPaymentTypeCodes.CreditCard),
            [15] = ("NestPay",                 OrderTrackingPaymentTypeCodes.CreditCard),
            [16] = ("Paycell",                 OrderTrackingPaymentTypeCodes.CreditCard),
            [17] = ("iyzipay",                 OrderTrackingPaymentTypeCodes.CreditCard),
            [18] = ("Hopi",                    OrderTrackingPaymentTypeCodes.GiftCode),
            [19] = ("PayByMe",                 OrderTrackingPaymentTypeCodes.CreditCard),
            [20] = ("Hediye Çeki",             OrderTrackingPaymentTypeCodes.GiftCode),
            [21] = ("PayGuru Mobil",           OrderTrackingPaymentTypeCodes.CreditCard),
            [22] = ("Paynet",                  OrderTrackingPaymentTypeCodes.CreditCard),
            [23] = ("Telr",                    OrderTrackingPaymentTypeCodes.CreditCard),
            [24] = ("Compay",                  OrderTrackingPaymentTypeCodes.CreditCard),
            [25] = ("PayTR",                   OrderTrackingPaymentTypeCodes.CreditCard),
            [26] = ("Maximum Mobil",           OrderTrackingPaymentTypeCodes.CreditCard),
            [27] = ("Mağazada Öde",            OrderTrackingPaymentTypeCodes.Bank)
        };

        /// <summary>Kapıda ödeme kodları (nakit ve kredi kartı); tahsilat teslimatta yapılır.</summary>
        private static readonly HashSet<int> CashOnDeliveryTypes = [2, 3];

        /// <summary>Ödeme tipi kapıda ödeme mi; tanımsız kodda false.</summary>
        internal static bool IsCashOnDelivery(int? paymentType) =>
            paymentType is int type && CashOnDeliveryTypes.Contains(type);

        /// <summary>Ödeme tipinin iade sınıfı; tanımsız kodda null.</summary>
        internal static string? ResolveCode(int? paymentType) =>
            paymentType is int type && Types.TryGetValue(type, out var match) ? match.Code : null;

        /// <summary>Ödeme tipinin müşteriye gösterilen adı; tanımsız kodda null.</summary>
        internal static string? ResolveName(int? paymentType) =>
            paymentType is int type && Types.TryGetValue(type, out var match) ? match.Name : null;
    }
}
