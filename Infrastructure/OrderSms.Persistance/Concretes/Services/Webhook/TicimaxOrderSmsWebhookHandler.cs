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
/// Ticimax sipariş bildirimini (<c>api/integrations/ticimax/webhook/order/{token}</c>) E-Ticaret SMS'e verir. Bildirim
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
    public string Resource => ExtensionWebhookCodes.Resources.Order;

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        // Ticimax data'sı: Siparis { ID, SiparisDurumu, SiparisNo, Tutar, UyeID, ... } (sarmalı ya da sarmalsız).
        var notice = new OrderSmsWebhookNotice(
            context.CompanyId,
            context.CompanyExtensionId,
            OrderSmsCodes.SourceProviders.Ticimax,
            ExtensionWebhookData.FindText(context.Data, "ID", "SiparisID"),
            ExtensionWebhookData.FindText(context.Data, "SiparisNo"),
            ExtensionWebhookData.FindText(context.Data, "SiparisDurumu"),
            context.Payload);

        var ack = await webhookService.AcceptAsync(notice, cancellationToken);
        return ack.IsAccepted
            ? ExtensionWebhookHandleResult.Handled(ack.Message)
            : ExtensionWebhookHandleResult.NotHandled(ack.Message);
    }
}
