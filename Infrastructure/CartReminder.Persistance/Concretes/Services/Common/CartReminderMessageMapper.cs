using CartReminder.Application.DTOs;
using CartReminder.Domain.Entities;
using Reasons = CartReminder.Domain.Constants.CartReminderCodes.Reasons;
using Statuses = CartReminder.Domain.Constants.CartReminderCodes.MessageStatuses;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>Hatırlatma kaydını panel yanıtına çevirir; telefon maskelenir.</summary>
internal static class CartReminderMessageMapper
{
    /// <summary>
    /// Panelden gönderilebilir mi. Gönderilen, gönderimi süren ya da sonucu bilinmeyen kayda (SMS gitmiş olabilir) ikinci SMS gitmez;
    /// ödemesi olan ya da kapanan sipariş de gönderilmez.
    /// </summary>
    public static bool CanSend(CartReminderMessage message) => message.StatusCode switch
    {
        Statuses.Waiting => true,
        Statuses.Failed => message.ReasonCode != Reasons.ResultUnknown,
        Statuses.Skipped => message.ReasonCode is not (Reasons.Paid or Reasons.OfflinePayment or Reasons.Closed),
        _ => false,
    };

    /// <summary>SMS'i gitmiş ya da gitmiş olabilecek kayıt.</summary>
    public static bool IsSent(CartReminderMessage message)
        => message.StatusCode is Statuses.Sent or Statuses.Sending
           || (message.StatusCode == Statuses.Failed && message.ReasonCode == Reasons.ResultUnknown);

    public static CartReminderMessageResponse ToResponse(CartReminderMessage message) => new(
        message.Id,
        message.DisplayNumber,
        message.OrderDate,
        message.OrderAmount,
        message.CurrencyCode,
        message.CustomerName,
        CartReminderPhoneNumber.Mask(message.PhoneNumber),
        message.Message,
        message.SmsProviderCode,
        message.StatusCode,
        message.StatusCode == Statuses.Sending
            ? "SMS gönderiliyor. Bu durumda kalırsa SMS gitmiş olabileceği için yeniden gönderilmez."
            : message.ReasonMessage,
        message.IsManual,
        message.StatusCode == Statuses.Waiting ? message.SendAfterDate : null,
        message.SentDate,
        message.TryCount,
        message.VoucherCode,
        message.VoucherDiscountType,
        message.VoucherDiscountValue,
        message.VoucherEndDate,
        message.VoucherError,
        message.CreatedDate,
        CanSend(message));
}
