using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Lead;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Push;

/// <summary>
/// Web Sitesi AI Asistanı'nın telefon bildirimleri. Sipariş bildirimi siparişin verildiği sohbeti açar; aynı siparişin
/// sonraki bildirimi telefonda öncekinin yerine geçer; mesaj bildiriminde bu, aynı sohbet için geçerlidir. Müşteri adı,
/// telefonu ve mesajı yalnız bildirim ve mail metnindedir (gönderim kaydına başlık yazılır). Hata yalnız loglanır.
/// </summary>
public sealed class StorefrontPushNotifier(
    IPushNotificationPublisher publisher,
    ILogger<StorefrontPushNotifier> logger) : IStorefrontPushNotifier
{
    private const int MaxErrorLength = 100;

    /// <summary>Telefonda aynı sohbetin yeni bildirimi öncekinin yerine geçer, mailde geçmez; her mesaja ayrı mail yazılmaz.</summary>
    private const int MessageEmailRepeatMinutes = 60;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <inheritdoc />
    public Task NotifyOrderSentAsync(StorefrontOrderPush order, CancellationToken cancellationToken = default) =>
        PublishOrderAsync(order, StorefrontPushTypes.NewOrder,
            $"Asistan üzerinden yeni sipariş · {Money(order)}",
            Join(order.CustomerName,
                string.IsNullOrWhiteSpace(order.OrderNumber) ? null : $"Sipariş {order.OrderNumber}",
                PaymentText(order))
            // Sipariş açıldı ama sitede mağazanın düzeltmesi gereken bir fark var.
            + (Shorten(order.ErrorMessage) is { } warning ? $". {warning}" : null),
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
    public async Task NotifyOrderCancelledAsync(StorefrontOrderCancelPush cancel, CancellationToken cancellationToken = default)
    {
        try
        {
            await publisher.PublishAsync(new PushNotificationMessage(
                cancel.CompanyId,
                StorefrontPushTypes.OrderCancelled,
                cancel.IsRequest ? $"Sipariş iptal talebi · {cancel.OrderNumber}" : $"Müşteri siparişini iptal etti · {cancel.OrderNumber}",
                Join(cancel.CustomerName, cancel.CustomerMobile, cancel.PaymentName) + CancelTodo(cancel),
                $"{StorefrontPushTypes.ConversationsUrl}?id={cancel.SessionId}",
                $"sf-cancel-{cancel.OrderNumber}",
                [cancel.SessionId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan sipariş iptali bildirimi gönderilemedi. SessionId={SessionId}", cancel.SessionId);
        }
    }

    /// <inheritdoc />
    public async Task NotifyOperatorRequestedAsync(StorefrontOperatorRequestPush request, CancellationToken cancellationToken = default)
    {
        try
        {
            await publisher.PublishAsync(new PushNotificationMessage(
                request.CompanyId,
                StorefrontPushTypes.OperatorRequested,
                request.IsReminder ? "Müşteri hâlâ yetkili bekliyor" : "Müşteri yetkili bekliyor",
                Join(request.VisitorName, request.VisitorPhone, request.Reason ?? "Asistanın çözemediği bir konu var"),
                $"{StorefrontPushTypes.ConversationsUrl}?id={request.SessionId}",
                $"sf-operator-{request.SessionId:N}",
                [request.SessionId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan yetkili isteği bildirimi gönderilemedi. SessionId={SessionId}", request.SessionId);
        }
    }

    /// <inheritdoc />
    public async Task NotifyLeadCreatedAsync(StorefrontLeadPush lead, CancellationToken cancellationToken = default)
    {
        try
        {
            await publisher.PublishAsync(new PushNotificationMessage(
                lead.CompanyId,
                StorefrontPushTypes.NewLead,
                "Sitenizden yeni talep",
                Join(lead.FullName, lead.Phone, lead.Topic, lead.PreferredTime is { } time ? $"uygun zaman: {time}" : null),
                StorefrontPushTypes.LeadsUrl,
                $"sf-lead-{lead.LeadId:N}",
                [lead.LeadId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan talep bildirimi gönderilemedi. LeadId={LeadId}", lead.LeadId);
        }
    }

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
                [message.SessionId.ToString()],
                EmailRepeatMinutes: MessageEmailRepeatMinutes), cancellationToken);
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
                // Sosyal medyadan verilen siparişin oturumu konuşmanın kimliğindedir; Sohbetler'de mesaj olarak açılır.
                $"{StorefrontPushTypes.ConversationsUrl}?{(order.ChannelCode is null ? "id" : "direct")}={order.SessionId}",
                $"sf-order-{order.OrderId:N}",
                [order.OrderId.ToString()]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan sipariş bildirimi gönderilemedi. Type={TypeCode} OrderId={OrderId}", typeCode, order.OrderId);
        }
    }

    /// <summary>Mağazanın iptalden sonra yapması gerekenler.</summary>
    private static string CancelTodo(StorefrontOrderCancelPush cancel) =>
        (cancel.IsRequest ? ". Talebi sitenizin panelinden sonuçlandırın." : ".")
        + (cancel.IsPaid ? " Ödenmişti; iadesini siz yapın." : "")
        + (cancel.IsExported ? " Başka programa da aktarılmış; orada da iptal edin." : "");

    private static string PaymentText(StorefrontOrderPush order) =>
        order.IsBankTransfer ? $"{order.PaymentName} (ödeme bekleniyor)" : order.PaymentName;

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
