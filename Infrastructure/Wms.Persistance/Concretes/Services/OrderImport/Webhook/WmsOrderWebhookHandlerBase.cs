using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.Services.Tenancy;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Wms.Application.Services;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.Transfers;

namespace Wms.Persistance.Concretes.Services.OrderImport.Webhook
{
    /// <summary>
    /// Sitenin sipariş bildirimlerini WMS'e veren işleyicilerin ortak kısmı. Bildirim eklenti katmanında doğrulanmış ve
    /// kaydedilmiştir; burada WMS'in bu şirkette kurulu ve mağazanın sipariş aktarım yönteminin Webhook olduğuna bakılır, gövdeden yalnız
    /// hangi siparişin değiştiği okunur (<see cref="ReadOrderKey"/>) ve sıraya alınır. Sipariş siteden okunur.
    /// </summary>
    public abstract class WmsOrderWebhookHandlerBase(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsOrderWebhookQueue queue) : IExtensionWebhookHandler
    {
        /// <inheritdoc />
        public string AppName => "RAFTAKİP (WMS)";

        /// <inheritdoc />
        public abstract string ProviderCode { get; }

        /// <inheritdoc />
        public IReadOnlyCollection<string> Resources { get; } =
            [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

        /// <inheritdoc />
        public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
        {
            // WMS'i kurulmamış (firma veritabanı olmayan) şirkette firma veritabanına hiç gidilmez.
            if (!companyDatabases.HasDatabase(context.CompanyId))
                return ExtensionWebhookHandleResult.NotHandled("WMS bu şirkette kurulu değil.");

            // Ayar firma veritabanındadır. Bildirimi alan isteğin scope'u öteki uygulamalarla ortaktır; şirket ayrı bir scope'ta seçilir.
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                scope.ServiceProvider.GetRequiredService<IWmsTenantScope>().Use(context.CompanyId);
                var closedReason = await scope.ServiceProvider.GetRequiredService<WmsTransferWebhookGate>()
                    .GetClosedReasonAsync(context.CompanyId, context.CompanyExtensionId, WmsIntegrationEntityType.Order, cancellationToken);
                if (closedReason is not null)
                    return ExtensionWebhookHandleResult.NotHandled(closedReason);
            }

            var orderKey = ReadOrderKey(context);
            if (string.IsNullOrWhiteSpace(orderKey))
                return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş numarası bulunamadı.");

            queue.Enqueue(new WmsOrderNotice(context.CompanyId, context.CompanyExtensionId, ProviderCode, orderKey.Trim()));
            return ExtensionWebhookHandleResult.Handled("sipariş WMS aktarım sırasına alındı.");
        }

        /// <summary>Gövdeden siparişin sitedeki kimliğini ya da numarasını okur.</summary>
        protected abstract string? ReadOrderKey(ExtensionWebhookContext context);
    }
}
