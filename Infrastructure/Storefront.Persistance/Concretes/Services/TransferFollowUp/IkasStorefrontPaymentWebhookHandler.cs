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
/// ikas'ın değişen sipariş bildirimini (<c>…/ikas/webhook/order/{token}</c>: store/order/updated) havale takibine verir: sohbette
/// havaleyle verilen siparişin ödemesi ikas'ta onaylanınca müşteriye zamanlanmış kontrolü beklemeden haber gider. ikas'ta ayrı ödeme
/// ya da havale bildirimi yoktur; ödemenin değişmesi siparişin değişmesi olarak gelir. Bildirim yalnız "şimdi bak" demektir: ödeme
/// durumu ikas'tan okunur.
/// </summary>
public sealed class IkasStorefrontPaymentWebhookHandler(IStorefrontTransferFollowUpService followUpService) : IExtensionWebhookHandler
{
    /// <summary>Havale takibinin ikas'a kaydettirdiği bildirim türleri.</summary>
    public static readonly IReadOnlyCollection<string> SubscribedResources = [ExtensionWebhookCodes.Resources.Order];

    /// <inheritdoc />
    public string AppName => "Web Sitesi AI Asistanı";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources => SubscribedResources;

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var notice = new StorefrontTransferNotice(
            context.CompanyId,
            context.CompanyExtensionId,
            IkasWebhookData.OrderId(context.Data),
            IkasWebhookData.OrderNumber(context.Data),
            ExternalCustomerId: null,
            IsTransferNotice: false);
        if (notice is { ExternalOrderNumber: null, ExternalOrderId: null })
            return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş numarası bulunamadı.");

        return await followUpService.RequestCheckAsync(notice, cancellationToken) > 0
            ? ExtensionWebhookHandleResult.Handled("siparişin ödemesi kontrol edilecek.")
            : ExtensionWebhookHandleResult.NotHandled("havalesi beklenen sohbet siparişi değil.");
    }
}
