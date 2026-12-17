using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Storefront.Application.DTOs.Attribution;
using Storefront.Application.Services;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <summary>
/// Ticimax'in sipariş (<c>…/webhook/order/{token}</c>) ve yeni sipariş (<c>…/order-created/{token}</c>) bildirimlerini
/// sohbetten gelen satışa verir: sohbete bağlı siparişin durumu güncellenir, yeni sipariş sohbetlerle karşılaştırılmak üzere
/// sıraya yazılır. Bildirimde telefon, ürün ve KDV'li tutar yoktur (<c>Tutar</c> KDV hariçtir); bunlar siteden okunur.
/// </summary>
public sealed partial class TicimaxStorefrontAttributionWebhookHandler(IStorefrontAttributionService attributionService) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "Web Sitesi AI Asistanı (satış raporu)";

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
        if (MarketplaceOrderNumber().IsMatch(number))
            return ExtensionWebhookHandleResult.NotHandled("pazaryeri siparişi.");

        var notice = new StorefrontOrderNotice(
            context.CompanyId,
            context.CompanyExtensionId,
            number,
            ExtensionWebhookData.FindText(context.Data, "ID", "SiparisID"),
            ExtensionWebhookData.FindText(context.Data, "UyeID"),
            Amount: null,
            ReadStatus(context),
            string.Equals(context.Resource, ExtensionWebhookCodes.Resources.OrderCreated, StringComparison.OrdinalIgnoreCase));

        var result = await attributionService.ApplyOrderNoticeAsync(notice, cancellationToken);
        return result.IsHandled
            ? ExtensionWebhookHandleResult.Handled(result.Message)
            : ExtensionWebhookHandleResult.NotHandled(result.Message);
    }

    /// <summary>"Yeni sipariş" bildiriminde durum ödenmiş siparişte de 0'dır; 0 yazılmaz, gerçek durum siteden okunur.</summary>
    private static int? ReadStatus(ExtensionWebhookContext context)
        => int.TryParse(ExtensionWebhookData.FindText(context.Data, "SiparisDurumu"), NumberStyles.None, CultureInfo.InvariantCulture, out var status)
            && status != StorefrontAttributionCodes.OrderStatuses.PreOrder
                ? status
                : null;

    /// <summary>Ticimax'in siteye aktardığı pazaryeri siparişi (TY-…, HB-…); sitede verilmediğinden sohbete bağlanmaz.</summary>
    [GeneratedRegex("^[A-Z][A-Z0-9]{1,4}-", RegexOptions.CultureInvariant)]
    private static partial Regex MarketplaceOrderNumber();
}
