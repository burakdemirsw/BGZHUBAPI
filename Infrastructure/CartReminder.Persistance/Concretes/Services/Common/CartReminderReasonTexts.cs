using System.Collections.Generic;
using CartReminder.Application.DTOs;
using CartReminder.Domain.Constants;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>SMS'in neden gitmediğinin panelde gösterilen Türkçe açıklamaları.</summary>
internal static class CartReminderReasonTexts
{
    private static readonly Dictionary<string, string> Texts = new()
    {
        [CartReminderCodes.Reasons.Paid] = "Müşteri ödemesini tamamladı ya da sipariş mağazada işleme alındı.",
        [CartReminderCodes.Reasons.OfflinePayment] = "Sipariş havale ya da kapıda ödeme gibi sonradan ödenecek bir yöntemle verilmiş.",
        [CartReminderCodes.Reasons.Closed] = "Sipariş iptal edilmiş, silinmiş, sitede kapanmış ya da pazaryerinden gelmiş.",
        [CartReminderCodes.Reasons.OrderedAgain] = "Müşteri bu siparişten sonra yeni bir sipariş verdi.",
        [CartReminderCodes.Reasons.OrderNotFound] = "Sipariş e-ticaret sitesinde bulunamadı.",
        [CartReminderCodes.Reasons.PhoneMissing] = "Siparişte geçerli bir cep telefonu yok.",
        [CartReminderCodes.Reasons.NoPermission] = "Müşterinin sitede SMS izni yok.",
        [CartReminderCodes.Reasons.Cooldown] = "Aynı müşteriye yakın zamanda başka bir siparişi için hatırlatma gönderildi.",
        [CartReminderCodes.Reasons.BelowMinimum] = "Sipariş tutarı ayarlardaki en az tutarın altında.",
        [CartReminderCodes.Reasons.Expired] = "Hatırlatma zamanında gönderilemedi; geç kalan SMS gönderilmez.",
        [CartReminderCodes.Reasons.SourceUnavailable] = "Sipariş siteden kontrol edilemedi; birazdan yeniden denenecek.",
        [CartReminderCodes.Reasons.ResultUnknown] = "SMS firmasından cevap alınamadı. SMS gitmiş olabileceği için yeniden gönderilmez.",
    };

    public static string Of(string reasonCode) => Texts[reasonCode];

    /// <summary>Siparişin ödeme durumu hatırlatmayı gerektirmiyorsa neden kodu; ödemesi yoksa null.</summary>
    public static string? ReasonOf(CartReminderPaymentState state) => state switch
    {
        CartReminderPaymentState.Paid => CartReminderCodes.Reasons.Paid,
        CartReminderPaymentState.OfflinePayment => CartReminderCodes.Reasons.OfflinePayment,
        CartReminderPaymentState.Closed => CartReminderCodes.Reasons.Closed,
        _ => null,
    };
}
