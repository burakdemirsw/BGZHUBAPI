using System;

namespace CartReminder.Application.DTOs;

/// <summary>Siparişin ödeme durumu, hatırlatma açısından.</summary>
public enum CartReminderPaymentState
{
    /// <summary>Ödemesi bulunmuyor; hatırlatma gider.</summary>
    Unpaid,

    /// <summary>Ödendi ya da mağaza siparişi işleme aldı.</summary>
    Paid,

    /// <summary>Havale, kapıda ödeme gibi sonradan ödenecek bir yöntemle verildi.</summary>
    OfflinePayment,

    /// <summary>İptal edildi, silindi ya da pazaryeri siparişi.</summary>
    Closed
}

/// <summary>E-ticaret sitesinden okunan sipariş; siteden bağımsız ortak model.</summary>
/// <param name="CustomerCode">Sitedeki üye kodu; üyesiz siparişte null.</param>
/// <param name="PaymentUrl">Siparişin ödeme sayfası; site vermiyorsa null.</param>
public sealed record CartReminderSourceOrder(
    string OrderNumber,
    DateTime OrderDateUtc,
    string? StatusName,
    CartReminderPaymentState PaymentState,
    string? CustomerCode,
    string? CustomerName,
    string? PhoneNumber,
    decimal? OrderAmount,
    string? CurrencyCode,
    string? PaymentUrl);
