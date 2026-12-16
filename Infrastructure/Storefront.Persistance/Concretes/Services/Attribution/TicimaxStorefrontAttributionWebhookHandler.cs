using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Storefront.Application.DTOs.Attribution;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <summary>
/// Ticimax'in sipariş (<c>…/webhook/order/{token}</c>) ve yeni sipariş (<c>…/order-created/{token}</c>) bildirimlerini
/// sohbetten gelen satışa verir: sohbete bağlı siparişin tutarı ve durumu bildirimden güncellenir, yeni siparişte üye son
/// 30 günde sohbet ettiyse olası satış olarak bağlanır. Bildirimde telefon ve e-posta yoktur; eşleşme üye numarasıyladır.
/// </summary>
public sealed class TicimaxStorefrontAttributionWebhookHandler(IStorefrontAttributionService attributionService) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "E-Ticaret AI Asistanı (satış raporu)";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources { get; } =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        // Ticimax data'sı: Siparis { ID, SiparisNo, UyeID, Tutar, SiparisDurumu, TeslimatAdresi, FaturaAdresi }.
        var number = ExtensionWebhookData.FindText(context.Data, "SiparisNo");
        if (string.IsNullOrWhiteSpace(number))
            return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş numarası yok.");

        var notice = new StorefrontOrderNotice(
            context.CompanyId,
            context.CompanyExtensionId,
            number,
            ExtensionWebhookData.FindText(context.Data, "ID", "SiparisID"),
            ExtensionWebhookData.FindText(context.Data, "UyeID"),
            decimal.TryParse(ExtensionWebhookData.FindText(context.Data, "Tutar"), NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) ? amount : null,
            int.TryParse(ExtensionWebhookData.FindText(context.Data, "SiparisDurumu"), NumberStyles.None, CultureInfo.InvariantCulture, out var status) ? status : null,
            string.Equals(context.Resource, ExtensionWebhookCodes.Resources.OrderCreated, StringComparison.OrdinalIgnoreCase));

        var result = await attributionService.ApplyOrderNoticeAsync(notice, cancellationToken);
        return result.IsHandled
            ? ExtensionWebhookHandleResult.Handled(result.Message)
            : ExtensionWebhookHandleResult.NotHandled(result.Message);
    }
}
