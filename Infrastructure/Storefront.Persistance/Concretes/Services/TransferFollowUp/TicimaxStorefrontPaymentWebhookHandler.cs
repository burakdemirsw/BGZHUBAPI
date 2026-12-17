using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.TransferFollowUp;

/// <summary>
/// Ticimax'in ödeme (<c>…/webhook/payment/{token}</c>), havale bildirimi (<c>…/transfer-notice/{token}</c>) ve sipariş
/// (<c>…/order/{token}</c>) bildirimlerini havale takibine verir. Bildirim yalnız "şimdi bak" demektir: ödemenin onaylanıp
/// onaylanmadığı siteden okunur.
/// </summary>
public sealed class TicimaxStorefrontPaymentWebhookHandler(IStorefrontTransferFollowUpService followUpService) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "Web Sitesi AI Asistanı";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources { get; } =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.Payment, ExtensionWebhookCodes.Resources.TransferNotice];

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var notice = ReadNotice(context);
        if (notice is { ExternalOrderNumber: null, ExternalOrderId: null, ExternalCustomerId: null })
            return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş ya da üye numarası bulunamadı.");

        return await followUpService.RequestCheckAsync(notice, cancellationToken) > 0
            ? ExtensionWebhookHandleResult.Handled("siparişin ödemesi kontrol edilecek.")
            : ExtensionWebhookHandleResult.NotHandled("havalesi beklenen sohbet siparişi değil.");
    }

    /// <summary>
    /// Ödeme ve havale bildirimlerinin gövdesi belgelenmemiştir; alan adları sipariş servisindekiler sayılır. Orada <c>ID</c>
    /// ödemenin / bildirimin kendi numarası olduğundan sipariş numarası yalnız sipariş bildiriminde <c>ID</c>'den okunur.
    /// </summary>
    internal static StorefrontTransferNotice ReadNotice(ExtensionWebhookContext context)
    {
        var isOrder = string.Equals(context.Resource, ExtensionWebhookCodes.Resources.Order, StringComparison.OrdinalIgnoreCase);
        return new StorefrontTransferNotice(
            context.CompanyId,
            context.CompanyExtensionId,
            isOrder ? ExtensionWebhookData.FindText(context.Data, "SiparisID", "ID") : ExtensionWebhookData.FindText(context.Data, "SiparisID"),
            ExtensionWebhookData.FindText(context.Data, "SiparisNo"),
            isOrder ? null : ExtensionWebhookData.FindText(context.Data, "UyeID"),
            string.Equals(context.Resource, ExtensionWebhookCodes.Resources.TransferNotice, StringComparison.OrdinalIgnoreCase));
    }
}
