#nullable enable
using System.Collections.Generic;
using Extension.Application.DTOs.Marketplace;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// ikas ödeme tipinin (<see cref="PaymentMethodTypeEnum"/>) müşteriye gösterilen adı ve iade sınıfı.
    /// Yeni bir tip çıkarsa yalnızca buraya satır eklenir.
    ///
    /// Kapıda ödeme kartla yapılsa da iade sınıfı hesaba iadedir: tutar kargo firmasının POS'undan
    /// çekildiği için mağaza karta iade yapamaz, müşteriden IBAN alınır (Ticimax ile aynı kural).
    /// </summary>
    internal static class IkasPaymentTypeMap
    {
        private static readonly Dictionary<PaymentMethodTypeEnum, (string Name, string? Code)> Types = new()
        {
            [PaymentMethodTypeEnum.CREDIT_CARD]             = ("Kredi Kartı",                OrderTrackingPaymentTypeCodes.CreditCard),
            [PaymentMethodTypeEnum.APP_PAYMENT]             = ("Uygulama ile Ödeme",         OrderTrackingPaymentTypeCodes.CreditCard),
            [PaymentMethodTypeEnum.BANK_REDIRECT]           = ("Banka ile Ödeme",            OrderTrackingPaymentTypeCodes.CreditCard),
            [PaymentMethodTypeEnum.DIRECT_DEBIT]            = ("Otomatik Ödeme",             OrderTrackingPaymentTypeCodes.CreditCard),
            [PaymentMethodTypeEnum.PAY_LATER]               = ("Sonra Öde",                  OrderTrackingPaymentTypeCodes.CreditCard),
            [PaymentMethodTypeEnum.SLICE_IT]                = ("Parçalı Ödeme",              OrderTrackingPaymentTypeCodes.CreditCard),
            [PaymentMethodTypeEnum.WALLET]                  = ("Dijital Cüzdan",             OrderTrackingPaymentTypeCodes.CreditCard),
            [PaymentMethodTypeEnum.MONEY_ORDER]             = ("Havale/EFT",                 OrderTrackingPaymentTypeCodes.Bank),
            [PaymentMethodTypeEnum.CASH]                    = ("Nakit",                      OrderTrackingPaymentTypeCodes.Bank),
            [PaymentMethodTypeEnum.CASH_ON_DELIVERY]        = ("Kapıda Ödeme (Nakit)",       OrderTrackingPaymentTypeCodes.Bank),
            [PaymentMethodTypeEnum.CREDIT_CARD_ON_DELIVERY] = ("Kapıda Ödeme (Kredi Kartı)", OrderTrackingPaymentTypeCodes.Bank),
            [PaymentMethodTypeEnum.BUY_ONLINE_PAY_AT_STORE] = ("Mağazada Öde",               OrderTrackingPaymentTypeCodes.Bank),
            [PaymentMethodTypeEnum.GIFT_CARD]               = ("Hediye Kartı",               OrderTrackingPaymentTypeCodes.GiftCode),
            [PaymentMethodTypeEnum.STORE_CREDIT]            = ("Mağaza Kredisi",             OrderTrackingPaymentTypeCodes.GiftCode),
            // Sınıfı bilinmeyen ödeme: iade yöntemi müşteriye dayatılmaz (Ticimax'taki tanımsız kod gibi).
            [PaymentMethodTypeEnum.OTHER]                   = ("Diğer",                      null)
        };

        /// <summary>Kapıda ödeme tipleri; tahsilat teslimatta yapılır.</summary>
        internal static bool IsCashOnDelivery(PaymentMethodTypeEnum type) =>
            type is PaymentMethodTypeEnum.CASH_ON_DELIVERY or PaymentMethodTypeEnum.CREDIT_CARD_ON_DELIVERY;

        internal static string? ResolveCode(PaymentMethodTypeEnum type) =>
            Types.TryGetValue(type, out var match) ? match.Code : null;

        internal static string? ResolveName(PaymentMethodTypeEnum type) =>
            Types.TryGetValue(type, out var match) ? match.Name : null;
    }

    /// <summary>
    /// ikas sipariş / paket / satır durum kodlarının müşteriye gösterilen Türkçe adları. Sipariş durumu
    /// (<see cref="OrderStatusEnum"/>), paket durumu (<c>orderPackageStatus</c>) ve satır durumu
    /// (<see cref="OrderLineItemStatusEnum"/>) aynı kod adlarını paylaştığı için tek sözlüktür.
    /// Tanımsız kodda kodun kendisi gösterilir.
    /// </summary>
    internal static class IkasStatusNameMap
    {
        private static readonly Dictionary<string, string> Names = new()
        {
            ["CREATED"]                 = "Sipariş Alındı",
            ["DRAFT"]                   = "Sipariş Alındı",
            ["WAITING_UPSELL_ACTION"]   = "Sipariş Alındı",
            ["UNFULFILLED"]             = "Sipariş Alındı",
            ["PLANNED"]                 = "Sipariş Alındı",
            ["WAITING_FOR_PACKAGING"]   = "Paketlenmeyi Bekliyor",
            ["READY_FOR_SHIPMENT"]      = "Kargoya Hazır",
            ["READY_FOR_PICK_UP"]       = "Teslim Almaya Hazır",
            ["PARTIALLY_FULFILLED"]     = "Kısmen Kargoya Verildi",
            ["FULFILLED"]               = "Kargoya Verildi",
            ["PARTIALLY_DELIVERED"]     = "Kısmen Teslim Edildi",
            ["DELIVERED"]               = "Teslim Edildi",
            ["UNABLE_TO_DELIVER"]       = "Teslim Edilemedi",
            ["ERROR"]                   = "Hata",
            ["CANCEL_REQUESTED"]        = "İptal Talep Edildi",
            ["CANCEL_REJECTED"]         = "İptal Talebi Reddedildi",
            ["PARTIALLY_CANCELLED"]     = "Kısmen İptal Edildi",
            ["CANCELLED"]               = "İptal Edildi",
            ["REFUND_REQUESTED"]        = "İade Talep Edildi",
            ["REFUND_REQUEST_ACCEPTED"] = "İade Talebi Kabul Edildi",
            ["REFUND_REJECTED"]         = "İade Talebi Reddedildi",
            ["PARTIALLY_REFUNDED"]      = "Kısmen İade Edildi",
            ["REFUNDED"]                = "İade Edildi",
            ["RETURN_PARCEL_WAITING"]   = "İade Kargosu Bekleniyor",
            ["RETURN_IN_TRANSIT"]       = "İade Kargoda",
            ["RETURN_DELIVERED"]        = "İade Teslim Alındı",
            ["RETURN_REJECTED"]         = "İade Reddedildi"
        };

        internal static string? Resolve(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;

            var key = code.Trim().ToUpperInvariant();
            return Names.TryGetValue(key, out var name) ? name : key;
        }
    }
}
