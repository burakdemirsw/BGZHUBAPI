using System.Collections.Generic;
using Application.Services.Tenancy;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Wms.Persistance.Concretes.Services.ItemImport.Webhook
{
    /// <summary>
    /// ikas'ın ürün bildirimini (<c>…/ikas/webhook/product/…</c>: store/product/created, store/product/updated) WMS'e verir. Adresi ikas'a,
    /// şirket RAFTAKİP → Ayarlar'da ürün aktarım yöntemini Webhook seçince biz kaydederiz (<see cref="Transfers.WmsTransferService"/>);
    /// başka bir uygulama kaydettiyse aynı adres kullanılır.
    /// </summary>
    public sealed class IkasWmsItemWebhookHandler(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsItemWebhookQueue queue) : WmsItemWebhookHandlerBase(scopeFactory, companyDatabases, queue)
    {
        /// <inheritdoc />
        public override string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

        /// <inheritdoc />
        public override IReadOnlyCollection<string> Resources { get; } = [ExtensionWebhookCodes.Resources.Product];

        /// <inheritdoc />
        protected override IEnumerable<string> ReadProductIds(ExtensionWebhookContext context)
            => IkasWebhookData.ProductIds(context.Resource, context.Data);
    }
}
