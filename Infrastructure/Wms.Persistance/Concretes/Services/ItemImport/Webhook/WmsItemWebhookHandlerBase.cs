using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services.Tenancy;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Microsoft.Extensions.DependencyInjection;
using Wms.Application.Services;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.Transfers;

namespace Wms.Persistance.Concretes.Services.ItemImport.Webhook
{
    /// <summary>
    /// Sitenin ürün bildirimlerini WMS'e veren işleyicilerin ortak kısmı. Bildirim eklenti katmanında doğrulanmış ve kaydedilmiştir;
    /// burada WMS'in bu şirkette kurulu ve mağazanın ürün aktarım yönteminin Webhook olduğuna bakılır, gövdeden yalnız hangi ürünün
    /// değiştiği okunur (<see cref="ReadProductIds"/>) ve sıraya alınır. Ürün siteden okunur.
    /// </summary>
    public abstract class WmsItemWebhookHandlerBase(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsItemWebhookQueue queue) : IExtensionWebhookHandler
    {
        /// <summary>Bir bildirimden sıraya alınan en fazla ürün.</summary>
        private const int MaxProductsPerNotice = 100;

        /// <inheritdoc />
        public string AppName => "RAFTAKİP (WMS)";

        /// <inheritdoc />
        public abstract string ProviderCode { get; }

        /// <inheritdoc />
        public abstract IReadOnlyCollection<string> Resources { get; }

        /// <inheritdoc />
        public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
        {
            // WMS'i kurulmamış (firma veritabanı olmayan) şirkette firma veritabanına hiç gidilmez.
            if (!companyDatabases.HasDatabase(context.CompanyId))
                return ExtensionWebhookHandleResult.NotHandled("WMS bu şirkette kurulu değil.");

            // Yöntem firma veritabanındadır. Bildirimi alan isteğin scope'u öteki uygulamalarla ortaktır; şirket ayrı bir scope'ta seçilir.
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                scope.ServiceProvider.GetRequiredService<IWmsTenantScope>().Use(context.CompanyId);
                var closedReason = await scope.ServiceProvider.GetRequiredService<WmsTransferWebhookGate>()
                    .GetClosedReasonAsync(context.CompanyId, context.CompanyExtensionId, WmsIntegrationEntityType.Product, cancellationToken);
                if (closedReason is not null)
                    return ExtensionWebhookHandleResult.NotHandled(closedReason);
            }

            var productIds = ReadProductIds(context)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .Distinct(StringComparer.Ordinal)
                .Take(MaxProductsPerNotice)
                .ToList();
            if (productIds.Count == 0)
                return ExtensionWebhookHandleResult.NotHandled("bildirimde ürün numarası bulunamadı.");

            foreach (var productId in productIds)
                queue.Enqueue(new WmsItemNotice(context.CompanyId, context.CompanyExtensionId, ProviderCode, productId));
            return ExtensionWebhookHandleResult.Handled("ürün WMS aktarım sırasına alındı.");
        }

        /// <summary>Gövdeden değişen ürünlerin sitedeki numaralarını okur.</summary>
        protected abstract IEnumerable<string> ReadProductIds(ExtensionWebhookContext context);
    }
}
