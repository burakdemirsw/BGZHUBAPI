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
/// ikas'ın değişen sipariş (<c>api/integrations/ikas/webhook/order/{token}</c>: store/order/updated) ve yeni sipariş
/// (<c>…/order-created/{token}</c>: store/order/created) bildirimlerini E-Ticaret SMS'e verir. Adresler firma siteyi E-Ticaret SMS'te
/// seçip kaydedince ikas'a API'den kaydedilir (<c>OrderSmsSettingService</c>). ikas'ın gövdesi siparişin tamamıdır: durum <see cref="IkasOrderSmsStatus"/> ile
/// buradan okunur. ikas siparişteki her değişikliği (not, ödeme, paket) bildirir; durumu aynı kalan bildirim "SMS daha önce açıldı"
/// diye atlanır, durum değişince yeni durumun SMS'i gider.
/// </summary>
public sealed class IkasOrderSmsWebhookHandler(IOrderSmsWebhookService webhookService) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "E-Ticaret SMS";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources { get; } =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var orderStatus = IkasWebhookData.Text(context.Data, "status");
        var statusCode = IkasOrderSmsStatus.Resolve(
            orderStatus,
            IkasWebhookData.Text(context.Data, "orderPackageStatus"),
            IkasWebhookData.Text(context.Data, "orderPaymentStatus"));
        // Durum geldi ama sipariş henüz verilmemiş (taslak, ödeme tamamlanmadı): SMS'i ilgilendirmez.
        if (statusCode is null && orderStatus is not null)
            return ExtensionWebhookHandleResult.NotHandled("sipariş henüz tamamlanmadı (taslak).");

        // Durum gelmediyse yeni sipariş bildiriminde siteden okunur; değişen sipariş bildirimi durumsuz kabul edilmez.
        var notice = new OrderSmsWebhookNotice(
            context.EventId,
            context.CompanyId,
            context.CompanyExtensionId,
            OrderSmsCodes.SourceProviders.Ikas,
            IkasWebhookData.OrderId(context.Data),
            IkasWebhookData.OrderNumber(context.Data),
            statusCode,
            string.Equals(context.Resource, ExtensionWebhookCodes.Resources.OrderCreated, StringComparison.OrdinalIgnoreCase),
            context.Payload);

        var ack = await webhookService.AcceptAsync(notice, cancellationToken);
        return ack.IsAccepted
            ? ExtensionWebhookHandleResult.Handled(ack.Message)
            : ExtensionWebhookHandleResult.NotHandled(ack.Message);
    }
}
