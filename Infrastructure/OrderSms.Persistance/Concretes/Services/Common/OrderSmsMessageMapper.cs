using OrderSms.Application.DTOs;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>Gönderim kaydını panel yanıtına çevirir; telefon maskelenir.</summary>
internal static class OrderSmsMessageMapper
{
    /// <summary>
    /// Panelden gönderilebilir mi: gönderilmemiş (başarısız, sonucu bilinmeyen ya da sessiz saatte bekleyen), metni ve
    /// numarası olan kayıt. Takip numarası bekleyen kaydın metni henüz yazılmadığı için gönderilemez.
    /// </summary>
    public static bool CanRetry(OrderSmsMessage message)
        => message.StatusCode is OrderSmsCodes.MessageStatuses.Failed or OrderSmsCodes.MessageStatuses.Sending
               or OrderSmsCodes.MessageStatuses.Held
           && !string.IsNullOrWhiteSpace(message.Message)
           && !string.IsNullOrWhiteSpace(message.PhoneNumber);

    public static OrderSmsMessageResponse ToResponse(OrderSmsMessage message) => new(
        message.Id,
        message.OrderNumber,
        message.ProviderStatusCode,
        string.IsNullOrWhiteSpace(message.ProviderStatusName) ? message.ProviderStatusCode : message.ProviderStatusName,
        message.CustomerName,
        OrderSmsPhoneNumber.Mask(message.PhoneNumber),
        message.Message,
        message.SmsProviderCode,
        message.StatusCode,
        message.TryCount,
        message.LastTryDate,
        message.SentDate,
        message.ErrorMessage,
        message.CreatedDate,
        CanRetry(message),
        message.StatusCode == OrderSmsCodes.MessageStatuses.Held ? message.SendAfterDate : null);
}
