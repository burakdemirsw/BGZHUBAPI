using Application.Services.Tenancy;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Wms.Persistance.Concretes.Services.OrderImport.Webhook
{
    /// <summary>
    /// Shopify'ın sipariş bildirimlerini (<c>…/shopify/webhook/order/…</c>: orders/updated, orders/cancelled; <c>…/order-created/…</c>:
    /// orders/create) WMS'e verir. Adresleri Shopify'a, şirket RAFTAKİP → Ayarlar'da bildirimle sipariş almayı açınca biz kaydederiz
    /// (<see cref="Transfers.WmsTransferService"/>); başka bir uygulama kaydettiyse aynı adres kullanılır.
    /// </summary>
    public sealed class ShopifyWmsOrderWebhookHandler(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsOrderWebhookQueue queue) : WmsOrderWebhookHandlerBase(scopeFactory, companyDatabases, queue)
    {
        /// <inheritdoc />
        public override string ProviderCode => ExtensionWebhookCodes.Providers.Shopify;

        /// <summary>
        /// Shopify gövdesi REST sipariş kaydıdır: önce GraphQL kimliği (<c>admin_graphql_api_id</c>), sonra sayısal kimlik, en son numara
        /// (<c>name</c>, "#1001"). Sipariş okuyucusu (<c>ShopifyOrderSourceAdapter</c>) üçünü de tanır.
        /// </summary>
        protected override string? ReadOrderKey(ExtensionWebhookContext context)
            => ExtensionWebhookData.FindText(context.Data, "admin_graphql_api_id", "id")
               ?? ExtensionWebhookData.FindText(context.Data, "name");
    }
}
