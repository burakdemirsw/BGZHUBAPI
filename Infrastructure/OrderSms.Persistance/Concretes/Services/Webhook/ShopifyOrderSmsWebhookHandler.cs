using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using OrderSms.Application.DTOs;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Persistance.Concretes.Sources;

namespace OrderSms.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Shopify'ın değişen sipariş (<c>api/integrations/shopify/webhook/order/{token}</c>: orders/updated) ve yeni sipariş
/// (<c>…/order-created/{token}</c>: orders/create) bildirimlerini E-Ticaret SMS'e verir. Adresler firma Shopify sitesini E-Ticaret SMS'te
/// seçip kaydedince Shopify'a API'den kaydedilir (<c>OrderSmsSettingService</c>). Gövde siparişin tamamıdır: durum
/// <see cref="ShopifyOrderSmsStatus"/> ile buradan okunur. Shopify siparişteki her değişikliği (not, etiket, ödeme, gönderi) bildirir;
/// durumu aynı kalan bildirim "SMS daha önce açıldı" diye atlanır, durum değişince yeni durumun SMS'i gider.
/// </summary>
public sealed class ShopifyOrderSmsWebhookHandler(IOrderSmsWebhookService webhookService) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "E-Ticaret SMS";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Shopify;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources { get; } =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var order = ShopifyOrderSmsWebhookOrder.Read(context.Data);
        if (order is null)
            return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş numarası yok.");

        var statusCode = ShopifyOrderSmsStatus.Resolve(order);
        if (statusCode is null)
            return ExtensionWebhookHandleResult.NotHandled("siparişin durumu SMS'i ilgilendirmiyor (stoğa geri alındı).");

        var notice = new OrderSmsWebhookNotice(
            context.EventId,
            context.CompanyId,
            context.CompanyExtensionId,
            OrderSmsCodes.SourceProviders.Shopify,
            string.IsNullOrEmpty(order.Id) ? null : order.Id,
            order.Number,
            statusCode,
            string.Equals(context.Resource, ExtensionWebhookCodes.Resources.OrderCreated, StringComparison.OrdinalIgnoreCase),
            context.Payload);

        var ack = await webhookService.AcceptAsync(notice, cancellationToken);
        return ack.IsAccepted
            ? ExtensionWebhookHandleResult.Handled(ack.Message)
            : ExtensionWebhookHandleResult.NotHandled(ack.Message);
    }
}
