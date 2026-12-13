using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Push;

/// <summary>
/// E-Ticaret AI Asistanı'nın telefon bildirimleri. Sipariş bildirimi siparişin verildiği sohbeti açar; aynı siparişin
/// sonraki bildirimi telefonda öncekinin yerine geçer; mesaj bildiriminde bu, aynı sohbet için geçerlidir. Müşteri adı,
/// telefonu ve mesajı yalnız bildirim metnindedir (gönderim kaydına başlık yazılır). Hata yalnız loglanır.
/// </summary>
public sealed class StorefrontPushNotifier(
    IPushNotificationPublisher publisher,
    ILogger<StorefrontPushNotifier> logger) : IStorefrontPushNotifier
{
    private const int MaxErrorLength = 100;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <inheritdoc />
    public Task NotifyOrderSentAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default) =>
        PublishOrderAsync(order, StorefrontPushTypes.NewOrder,
            $"Asistan üzerinden yeni sipariş · {Money(order)}",
            Join(order.CustomerName,
                string.IsNullOrWhiteSpace(order.OrderNumber) ? null : $"Sipariş {order.OrderNumber}",
                PaymentText(order)),
            cancellationToken);

    /// <inheritdoc />
    public Task NotifyOrderUncertainAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default) =>
        PublishOrderAsync(order, StorefrontPushTypes.OrderUncertain,
            $"Sonucu belirsiz sipariş · {Money(order)}",
            Join(order.CustomerName, order.CustomerMobile, PaymentText(order))
            + ". Sipariş sitenize gönderildi ama sonucu alınamadı; sitede açılıp açılmadığını kontrol edip müşteriye dönün.",
            cancellationToken);

    /// <inheritdoc />
    public Task NotifyOrderFailedAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default) =>
        PublishOrderAsync(order, StorefrontPushTypes.OrderFailed,
            $"Sipariş oluşturulamadı · {Money(order)}",
            Join(order.CustomerName, order.CustomerMobile)
            + (Shorten(order.ErrorMessage) is { } error ? $". {error}" : "."),
            cancellationToken);

    /// <inheritdoc />
    public Task NotifyPaidOrderProblemAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default) =>
        PublishOrderAsync(order, StorefrontPushTypes.OrderFailed,
            $"Ödeme alındı, siparişi kontrol edin · {Money(order)}",
            Join(order.CustomerName, order.CustomerMobile) + $". {order.ErrorMessage}",
            cancellationToken);

    /// <inheritdoc />
    public async Task NotifyCatalogSyncFailedAsync(Guid companyId, Guid companyExtensionId, string? errorMessage, CancellationToken cancellationToken = default)
    {
        try
        {
            var error = Shorten(errorMessage);
            await publisher.PublishAsync(new PushNotificationMessage(
                companyId,
                StorefrontPushTypes.CatalogSyncFailed,
                "Ürün listesi güncellenemiyor",
                "Asistan ürünleri sitenizden okuyamıyor; ürün, fiyat ve stok bilgisi güncel olmayabilir." + (error is null ? "" : $" Hata: {error}"),
                StorefrontPushTypes.SettingsMenuUrl,
                $"sf-catalog-{companyExtensionId:N}"), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan ürün listesi bildirimi gönderilemedi. CompanyId={CompanyId}", companyId);
        }
    }

    /// <inheritdoc />
    public async Task NotifyMessageReceivedAsync(StorefrontMessagePush message, CancellationToken cancellationToken = default)
    {
        try
        {
            // Şirket yalnız cevabını bekleyen sohbetleri istediyse asistanın cevaplayacağı mesajda bildirim gitmez
            if (!message.IsWaitingOperator
                && (await publisher.GetTypeStateAsync(message.CompanyId, StorefrontPushTypes.NewMessage, cancellationToken)).ParameterValue == 1)
                return;

            await publisher.PublishAsync(new PushNotificationMessage(
                message.CompanyId,
                StorefrontPushTypes.NewMessage,
                message.IsWaitingOperator ? "Sitenizden yeni mesaj · cevabınızı bekliyor" : "Sitenizden yeni mesaj",
                Join(message.VisitorName, message.Preview),
                $"{StorefrontPushTypes.ConversationsUrl}?id={message.SessionId}",
                $"sf-message-{message.SessionId:N}",
                [message.SessionId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan mesaj bildirimi gönderilemedi. SessionId={SessionId}", message.SessionId);
        }
    }

    private async Task PublishOrderAsync(StorefrontOrderPush order, string typeCode, string title, string body, CancellationToken cancellationToken)
    {
        try
        {
            await publisher.PublishAsync(new PushNotificationMessage(
                order.CompanyId,
                typeCode,
                title,
                body,
                $"{StorefrontPushTypes.ConversationsUrl}?id={order.SessionId}",
                $"sf-order-{order.OrderId:N}",
                [order.OrderId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan sipariş bildirimi gönderilemedi. Type={TypeCode} OrderId={OrderId}", typeCode, order.OrderId);
        }
    }

    private static string PaymentText(StorefrontOrderPush order) => order switch
    {
        { IsBankTransfer: true } => $"{order.PaymentName} (ödeme bekleniyor)",
        { IsPaid: true } => $"{order.PaymentName} (ödendi)",
        _ => order.PaymentName,
    };

    /// <summary>"1.250,00 TL"</summary>
    private static string Money(StorefrontOrderPush order)
    {
        var currency = string.Equals(order.CurrencyCode, "TRY", StringComparison.OrdinalIgnoreCase) ? "TL" : order.CurrencyCode;
        return $"{order.GrandTotal.ToString("N2", Turkish)} {currency}";
    }

    private static string Join(params string?[] parts) =>
        string.Join(" · ", Array.FindAll(parts, p => !string.IsNullOrWhiteSpace(p)));

    private static string? Shorten(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var text = value.Trim();
        return text.Length <= MaxErrorLength ? text : text[..(MaxErrorLength - 1)] + "…";
    }
}
