using Application.Services.Tenancy;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Wms.Persistance.Concretes.Services.OrderImport.Webhook
{
    /// <summary>
    /// Ticimax'in sipariş (<c>…/webhook/order/{token}</c>) ve yeni sipariş (<c>…/order-created/{token}</c>) bildirimlerini WMS'e
    /// verir. Adresleri firma Ticimax panelinin Webhook ekranına girer (öteki uygulamalarla aynı adres).
    /// </summary>
    public sealed class TicimaxWmsOrderWebhookHandler(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsOrderWebhookQueue queue) : WmsOrderWebhookHandlerBase(scopeFactory, companyDatabases, queue)
    {
        /// <inheritdoc />
        public override string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

        /// <summary>Ticimax data'sı: Siparis { ID, SiparisNo, … } (sarmalı ya da sarmalsız). Sipariş önce kimliğiyle okunur.</summary>
        protected override string? ReadOrderKey(ExtensionWebhookContext context)
            => ExtensionWebhookData.FindText(context.Data, "ID", "SiparisID") ?? ExtensionWebhookData.FindText(context.Data, "SiparisNo");
    }
}
