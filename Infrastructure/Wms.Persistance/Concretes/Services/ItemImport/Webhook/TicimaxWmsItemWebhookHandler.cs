using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Application.Services.Tenancy;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Wms.Persistance.Concretes.Services.ItemImport.Webhook
{
    /// <summary>
    /// Ticimax'in ürün bildirimini (<c>…/ticimax/webhook/product/{token}</c>) WMS'e verir. Adresi firma Ticimax panelinin Webhook ekranına
    /// girer (öteki uygulamalarla aynı adres).
    /// </summary>
    public sealed class TicimaxWmsItemWebhookHandler(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsItemWebhookQueue queue) : WmsItemWebhookHandlerBase(scopeFactory, companyDatabases, queue)
    {
        /// <inheritdoc />
        public override string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

        /// <inheritdoc />
        public override IReadOnlyCollection<string> Resources { get; } = [ExtensionWebhookCodes.Resources.Product];

        /// <summary>
        /// Ticimax'in ürün bildirimi belgelenmemiştir: kayıt ürün kartı ya da varyasyon listesidir. Varyasyonda <c>ID</c> varyasyonun
        /// numarasıdır, ürün <c>UrunKartiID</c>'dedir; bu yüzden önce <c>UrunKartiID</c>, yoksa <c>ID</c> okunur (Web Sitesi AI
        /// Asistanı'nın ürün bildirimiyle aynı kural).
        /// </summary>
        protected override IEnumerable<string> ReadProductIds(ExtensionWebhookContext context)
            => ExtensionWebhookData.Records(context.Data).Select(ReadProductId).OfType<string>();

        private static string? ReadProductId(JsonObject? data)
            => ReadId(data, "UrunKartiID") ?? ReadId(data, "ID");

        private static string? ReadId(JsonObject? data, string field)
            => int.TryParse(ExtensionWebhookData.FindText(data, field), NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
                ? id.ToString(CultureInfo.InvariantCulture)
                : null;
    }
}
