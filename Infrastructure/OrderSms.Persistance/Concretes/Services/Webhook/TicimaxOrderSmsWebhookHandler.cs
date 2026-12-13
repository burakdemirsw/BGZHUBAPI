using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using OrderSms.Application.DTOs;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;

namespace OrderSms.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Ticimax'in sipariş (<c>api/integrations/ticimax/webhook/order/{token}</c>) ve yeni sipariş (<c>…/order-created/{token}</c>)
/// bildirimlerini E-Ticaret SMS'e verir. Bildirim
/// eklenti katmanında doğrulanmış ve kaydedilmiştir; burada yalnız sipariş alanları okunup SMS kuyruğuna alınır.
/// Ticimax'in bütün sipariş işlemleri aynı adrese gelebilir; durumu olmayanlar SMS'i ilgilendirmez.
/// </summary>
public sealed class TicimaxOrderSmsWebhookHandler(IOrderSmsWebhookService webhookService) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "E-Ticaret SMS";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources { get; } =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var isOrderCreated = string.Equals(context.Resource, ExtensionWebhookCodes.Resources.OrderCreated, StringComparison.OrdinalIgnoreCase);
        var statusCode = ExtensionWebhookData.FindText(context.Data, "SiparisDurumu");
        // "Sipariş Oluştu" verisinde durumun sayı geldiği doğrulanmadı: sayı değilse (ör. durum adı) siteden okunur.
        if (isOrderCreated && !int.TryParse(statusCode, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            statusCode = null;

        // Ticimax data'sı: Siparis { ID, SiparisDurumu, SiparisNo, Tutar, UyeID, ... } (sarmalı ya da sarmalsız).
        var notice = new OrderSmsWebhookNotice(
            context.EventId,
            context.CompanyId,
            context.CompanyExtensionId,
            OrderSmsCodes.SourceProviders.Ticimax,
            ExtensionWebhookData.FindText(context.Data, "ID", "SiparisID"),
            ExtensionWebhookData.FindText(context.Data, "SiparisNo"),
            statusCode,
            isOrderCreated,
            context.Payload);

        var ack = await webhookService.AcceptAsync(notice, cancellationToken);
        return ack.IsAccepted
            ? ExtensionWebhookHandleResult.Handled(ack.Message)
            : ExtensionWebhookHandleResult.NotHandled(ack.Message);
    }
}
