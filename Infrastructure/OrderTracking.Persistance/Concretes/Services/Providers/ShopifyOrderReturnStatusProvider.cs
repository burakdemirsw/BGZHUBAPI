#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// İade talebini Shopify siparişine etiketle yazar. Shopify'da mağazanın tanımladığı sipariş durumu yoktur (ödeme ve gönderim
    /// durumu Shopify'ındır); talebin adımı siparişin etiketinde görünür ("İade Talebi Alındı"), mağaza panelde etikete göre
    /// süzer. Etiketlerden biri aynı anda tek durumdur: yenisi eklenince öteki iade etiketleri kalkar. Talep kalkınca talebin
    /// koyduğu etiketler silinir; mağazanın kendi etiketlerine dokunulmaz. Bağlantının <c>write_orders</c> izni gerekir.
    /// </summary>
    public sealed class ShopifyOrderReturnStatusProvider : IOrderReturnStatusProvider
    {
        private const string SiteName = "Shopify";

        private const string RequestedCode = "return_requested";
        private const string PartialRequestedCode = "partial_return_requested";
        private const string ApprovedCode = "return_approved";
        private const string RejectedCode = "return_rejected";

        /// <summary>Durum kodu → siparişe yazılan etiket. Kod ayarda saklanır, değişmez; etiket Shopify panelinde görünür.</summary>
        private static readonly IReadOnlyDictionary<string, string> Tags = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RequestedCode] = "İade Talebi Alındı",
            [PartialRequestedCode] = "Kısmi İade Talebi",
            [ApprovedCode] = "İade Onaylandı",
            [RejectedCode] = "İade Reddedildi",
        };

        /// <summary>Talep açılınca yalnız talep etiketleri seçilebilir; onay / ret etiketi talebin sonucudur.</summary>
        private static readonly IReadOnlyList<OrderReturnStatusOption> Options =
        [
            ToOption(RequestedCode, isReturnStatus: true),
            ToOption(PartialRequestedCode, isReturnStatus: true),
            ToOption(ApprovedCode, isReturnStatus: false),
            ToOption(RejectedCode, isReturnStatus: false),
        ];

        private readonly IShopifyOrderService _orderService;
        private readonly IShopifyOrderDetailService _orderDetailService;

        public ShopifyOrderReturnStatusProvider(IShopifyOrderService orderService, IShopifyOrderDetailService orderDetailService)
        {
            _orderService = orderService;
            _orderDetailService = orderDetailService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Shopify;

        /// <inheritdoc />
        public IReadOnlyList<OrderReturnStatusOption> Statuses => Options;

        /// <inheritdoc />
        public OrderReturnStatusRule SuggestedRule { get; } = new(
            IsEnabled: false,
            RequestedStatusCode: RequestedCode,
            PartialRequestedStatusCode: PartialRequestedCode,
            ApprovedStatusCode: ApprovedCode,
            RejectedStatusCode: RejectedCode);

        /// <inheritdoc />
        public async Task MarkRequestedAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            bool isFullReturn,
            CancellationToken cancellationToken = default)
        {
            var fullReturnTag = TagOf(rule.RequestedStatusCode);
            if ((isFullReturn ? fullReturnTag : TagOf(rule.PartialRequestedStatusCode)) is not { } target)
                return;

            var order = await FindOrderAsync(companyId, orderNumber, cancellationToken);
            if (IsFinished(order))
                return;

            // Siparişin tamamı için alınmış talep, sonraki kısmi taleple daraltılmaz.
            var tags = await _orderDetailService.GetTagsAsync(companyId, order.Id, cancellationToken);
            if (HasTag(tags, target) || (fullReturnTag is not null && HasTag(tags, fullReturnTag)))
                return;

            await SetTagAsync(companyId, order.Id, tags, target, cancellationToken);
        }

        /// <inheritdoc />
        public async Task MarkDecidedAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            bool isApproved,
            CancellationToken cancellationToken = default)
        {
            if (TagOf(isApproved ? rule.ApprovedStatusCode : rule.RejectedStatusCode) is not { } target)
                return;

            var order = await FindOrderAsync(companyId, orderNumber, cancellationToken);
            if (IsFinished(order))
                return;

            var tags = await _orderDetailService.GetTagsAsync(companyId, order.Id, cancellationToken);
            if (HasTag(tags, target))
                return;

            await SetTagAsync(companyId, order.Id, tags, target, cancellationToken);
        }

        /// <inheritdoc />
        public async Task RestoreAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            CancellationToken cancellationToken = default)
        {
            // Talebin koymuş olabileceği etiketler; ret etiketi talebin kalkmasıyla anlamını yitirmez, kalır.
            var claimTags = new[] { RequestedCode, PartialRequestedCode, rule.ApprovedStatusCode }
                .Select(TagOf)
                .OfType<string>()
                .ToList();

            var order = await FindOrderAsync(companyId, orderNumber, cancellationToken);
            var tags = await _orderDetailService.GetTagsAsync(companyId, order.Id, cancellationToken);
            var present = tags.Where(tag => claimTags.Contains(tag, StringComparer.OrdinalIgnoreCase)).ToList();
            if (present.Count == 0)
                return;

            await RunAsync(() => _orderDetailService.RemoveTagsAsync(companyId, order.Id, present, cancellationToken));
        }

        /// <summary>Hedef etiketi ekler, öteki iade etiketlerini kaldırır: önce eklenir, kaldırma düşerse talebin adımı yine görünür.</summary>
        private async Task SetTagAsync(
            Guid companyId,
            string orderId,
            IReadOnlyList<string> tags,
            string target,
            CancellationToken cancellationToken)
        {
            await RunAsync(() => _orderDetailService.AddTagsAsync(companyId, orderId, [target], cancellationToken));

            var others = tags
                .Where(tag => !string.Equals(tag, target, StringComparison.OrdinalIgnoreCase)
                              && Tags.Values.Contains(tag, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (others.Count > 0)
                await RunAsync(() => _orderDetailService.RemoveTagsAsync(companyId, orderId, others, cancellationToken));
        }

        private async Task<ShopifySiteOrder> FindOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken) =>
            await _orderService.FindOrderAsync(companyId, orderNumber, cancellationToken)
            ?? throw AppErrors.OrderTrackingOrderNotFound;

        /// <summary>İptal edilmiş ya da parası iade edilmiş sipariş; talebin adımı yazılmaz.</summary>
        private static bool IsFinished(ShopifySiteOrder order) =>
            ShopifyOrderStatusKeys.Resolve(order) is ShopifyOrderStatusKeys.Cancelled or ShopifyOrderStatusKeys.Refunded;

        private static async Task RunAsync(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (ShopifyRequestRejectedException ex)
            {
                throw AppErrors.OrderTrackingSiteOrderUpdateRejected(SiteName, ex.Message);
            }
        }

        private static bool HasTag(IReadOnlyList<string> tags, string tag) => tags.Contains(tag, StringComparer.OrdinalIgnoreCase);

        private static string? TagOf(string? code) => code is null ? null : Tags.GetValueOrDefault(code.Trim());

        private static OrderReturnStatusOption ToOption(string code, bool isReturnStatus) =>
            new(code, $"{Tags[code]} (etiket)", isReturnStatus);
    }
}
