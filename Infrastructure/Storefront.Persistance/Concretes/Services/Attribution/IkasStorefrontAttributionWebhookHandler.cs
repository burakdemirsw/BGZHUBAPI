using System;
using System.Collections.Generic;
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
/// ikas'ın değişen sipariş (<c>…/ikas/webhook/order/{token}</c>: store/order/updated) ve yeni sipariş (<c>…/order-created/…</c>:
/// store/order/created) bildirimlerini sohbetten gelen satışa verir (Ticimax'teki gibi): sohbete bağlı siparişin tutarı ve durumu
/// bildirimden güncellenir, yeni sipariş sohbetlerle karşılaştırılmak üzere sıraya yazılır.
/// </summary>
public sealed class IkasStorefrontAttributionWebhookHandler(IStorefrontAttributionService attributionService) : IExtensionWebhookHandler
{
    /// <summary>Satış raporunun ikas'a kaydettirdiği bildirim türleri.</summary>
    public static readonly IReadOnlyCollection<string> SubscribedResources =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

    /// <summary>
    /// ikas sipariş durumunun kayıttaki karşılığı. Kayıt tek sayı tutar ve rapor ciroya sayılmayan durumları
    /// <see cref="StorefrontAttributionCodes.ExcludedTicimaxStatuses"/>'tan okur; ikas durumu oradaki anlamıyla yazılır: ödemesi
    /// tamamlanmamış 0, iptal 8, iade 9, diğerleri (kısmi iptal / iade dahil) ciroya sayılan 2. Listede olmayan durum kayıttakini
    /// değiştirmez.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, int> StatusCodes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["DRAFT"] = 0,
        ["WAITING_UPSELL_ACTION"] = 0,
        ["CREATED"] = 2,
        ["PARTIALLY_CANCELLED"] = 2,
        ["PARTIALLY_REFUNDED"] = 2,
        ["REFUND_REQUESTED"] = 2,
        ["REFUND_REJECTED"] = 2,
        ["CANCELLED"] = 8,
        ["REFUNDED"] = 9,
    };

    /// <inheritdoc />
    public string AppName => "Web Sitesi AI Asistanı (satış raporu)";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources => SubscribedResources;

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var number = IkasWebhookData.OrderNumber(context.Data);
        if (string.IsNullOrWhiteSpace(number))
            return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş numarası yok.");

        var notice = new StorefrontOrderNotice(
            context.CompanyId,
            context.CompanyExtensionId,
            number,
            IkasWebhookData.OrderId(context.Data),
            IkasWebhookData.CustomerId(context.Data),
            IkasWebhookData.OrderTotal(context.Data),
            IkasWebhookData.Text(context.Data, "status") is { } status && StatusCodes.TryGetValue(status, out var code) ? code : null,
            string.Equals(context.Resource, ExtensionWebhookCodes.Resources.OrderCreated, StringComparison.OrdinalIgnoreCase));

        var result = await attributionService.ApplyOrderNoticeAsync(notice, cancellationToken);
        return result.IsHandled
            ? ExtensionWebhookHandleResult.Handled(result.Message)
            : ExtensionWebhookHandleResult.NotHandled(result.Message);
    }
}
