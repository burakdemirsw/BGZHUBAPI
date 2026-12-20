using Application.Services.Tenancy;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Wms.Persistance.Concretes.Services.OrderImport.Webhook
{
    /// <summary>
    /// ikas'ın sipariş bildirimlerini (<c>…/ikas/webhook/order/…</c>: store/order/updated; <c>…/order-created/…</c>:
    /// store/order/created) WMS'e verir. ikas'a bu adresleri başka bir uygulama kaydettiyse (Akıllı Uyarılar, E-Ticaret SMS)
    /// bildirim WMS'e de gelir; WMS kendisi kaydettirmez.
    /// </summary>
    public sealed class IkasWmsOrderWebhookHandler(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsOrderWebhookQueue queue) : WmsOrderWebhookHandlerBase(scopeFactory, companyDatabases, queue)
    {
        /// <inheritdoc />
        public override string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

        /// <summary>ikas data'sı siparişin kendisidir: önce numara, sonra kimlik (sipariş okuyucusu ikisini de tanır).</summary>
        protected override string? ReadOrderKey(ExtensionWebhookContext context)
            => IkasWebhookData.OrderNumber(context.Data) ?? IkasWebhookData.OrderId(context.Data);
    }
}
