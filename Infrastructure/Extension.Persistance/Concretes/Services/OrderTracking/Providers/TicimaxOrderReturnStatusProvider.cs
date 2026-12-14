#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.OrderTracking.Providers
{
    /// <summary>
    /// İade talebini Ticimax siparişine yazar: hedef durumlar şirketin kuralından gelir (<see cref="OrderReturnStatusRule"/>,
    /// kod <see cref="WebSiparisDurumlari"/> sayısıdır). Talep kalkınca sipariş, Ticimax'ın durum geçmişindeki önceki
    /// durumuna döner.
    /// </summary>
    public sealed class TicimaxOrderReturnStatusProvider : IOrderReturnStatusProvider
    {
        /// <summary>İade akışının seçilebilen durumları, gösterim sırasıyla.</summary>
        private static readonly WebSiparisDurumlari[] ReturnStatuses =
        [
            WebSiparisDurumlari.IadeTalepAlindi,
            WebSiparisDurumlari.KismiIadeTalebi,
            WebSiparisDurumlari.IadeUlastiOdemeYapilacak,
            WebSiparisDurumlari.IadeOdemeYapildi,
            WebSiparisDurumlari.KismiIadeYapildi,
            WebSiparisDurumlari.Iade
        ];

        /// <summary>
        /// Talep sonuçlanınca seçilebilen diğer durumlar. İptal ve silme siparişi kapattığı, onay / ödeme bekleme siparişi
        /// başa aldığı için seçtirilmez.
        /// </summary>
        private static readonly WebSiparisDurumlari[] FulfillmentStatuses =
        [
            WebSiparisDurumlari.TeslimEdildi,
            WebSiparisDurumlari.KargoyaVerildi,
            WebSiparisDurumlari.TeslimEdilemedi,
            WebSiparisDurumlari.Onaylandi,
            WebSiparisDurumlari.Paketleniyor,
            WebSiparisDurumlari.TedarikEdiliyor
        ];

        /// <summary>İade talebinin açık olduğunu gösteren durumlar; kural sonradan değişse de önceki duruma döndürülür.</summary>
        private static readonly WebSiparisDurumlari[] RequestedStatuses =
        [
            WebSiparisDurumlari.IadeTalepAlindi,
            WebSiparisDurumlari.KismiIadeTalebi
        ];

        /// <summary>İptal edilmiş ya da iadesi tamamlanmış sipariş; talebin sonucu bu durumları değiştirmez.</summary>
        private static readonly HashSet<WebSiparisDurumlari> FinishedStatuses =
        [
            WebSiparisDurumlari.Iptal,
            WebSiparisDurumlari.Iade,
            WebSiparisDurumlari.Silinmis,
            WebSiparisDurumlari.IadeOdemeYapildi,
            WebSiparisDurumlari.TeslimOncesiIptal
        ];

        /// <summary>Yeni talebin geri almadığı durumlar: bitmiş siparişler, iadesi mağazaya ulaşmış ve iptali istenmiş olanlar.</summary>
        private static readonly HashSet<WebSiparisDurumlari> ClosedStatuses =
        [
            .. FinishedStatuses,
            WebSiparisDurumlari.IadeUlastiOdemeYapilacak,
            WebSiparisDurumlari.IptalTalebi
        ];

        private static readonly IReadOnlyList<OrderReturnStatusOption> Options =
        [
            .. ReturnStatuses.Select(status => ToOption(status, isReturnStatus: true)),
            .. FulfillmentStatuses.Select(status => ToOption(status, isReturnStatus: false))
        ];

        private readonly ITicimaxService _ticimaxService;

        public TicimaxOrderReturnStatusProvider(ITicimaxService ticimaxService)
        {
            _ticimaxService = ticimaxService;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ticimax;

        /// <inheritdoc />
        public IReadOnlyList<OrderReturnStatusOption> Statuses => Options;

        /// <inheritdoc />
        public OrderReturnStatusRule SuggestedRule { get; } = new(
            IsEnabled: false,
            RequestedStatusCode: ToCode(WebSiparisDurumlari.IadeTalepAlindi),
            PartialRequestedStatusCode: ToCode(WebSiparisDurumlari.KismiIadeTalebi),
            ApprovedStatusCode: null,
            RejectedStatusCode: null);

        /// <inheritdoc />
        public async Task MarkRequestedAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            bool isFullReturn,
            CancellationToken cancellationToken = default)
        {
            var fullReturnStatus = ParseOrNull(rule.RequestedStatusCode);
            if ((isFullReturn ? fullReturnStatus : ParseOrNull(rule.PartialRequestedStatusCode)) is not { } target)
                return;

            var order = await FindOrderAsync(companyId, orderNumber, cancellationToken);
            var current = (WebSiparisDurumlari)order.Durum;

            // Siparişin tamamı için alınmış talep, sonraki kısmi taleple daraltılmaz.
            if (current == target || current == fullReturnStatus || ClosedStatuses.Contains(current))
                return;

            await _ticimaxService.SetReturnStatusAsync(companyId, order, target, cancellationToken);
        }

        /// <inheritdoc />
        public async Task MarkDecidedAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            bool isApproved,
            CancellationToken cancellationToken = default)
        {
            if (ParseOrNull(isApproved ? rule.ApprovedStatusCode : rule.RejectedStatusCode) is not { } target)
                return;

            var order = await FindOrderAsync(companyId, orderNumber, cancellationToken);
            var current = (WebSiparisDurumlari)order.Durum;

            // Bitmiş siparişe dokunulmaz; o durumu talep açılırken kuralın kendisi koyduysa sipariş bitmiş sayılmaz.
            var isSetByRule = current == ParseOrNull(rule.RequestedStatusCode) || current == ParseOrNull(rule.PartialRequestedStatusCode);
            if (current == target || (FinishedStatuses.Contains(current) && !isSetByRule))
                return;

            await _ticimaxService.SetReturnStatusAsync(companyId, order, target, cancellationToken);
        }

        /// <inheritdoc />
        public async Task RestoreAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            CancellationToken cancellationToken = default)
        {
            // Talebin koymuş olabileceği durumlar. Teslim edildi gibi bir durum iade akışına ait olmadığı için sayılmaz:
            // siparişin kendi geçmişinden de gelmiş olabilir.
            var claimStatuses = new[] { rule.RequestedStatusCode, rule.PartialRequestedStatusCode, rule.ApprovedStatusCode }
                .Select(ParseOrNull)
                .OfType<WebSiparisDurumlari>()
                .Intersect(ReturnStatuses)
                .Union(RequestedStatuses)
                .ToHashSet();

            var order = await FindOrderAsync(companyId, orderNumber, cancellationToken);
            if (!claimStatuses.Contains((WebSiparisDurumlari)order.Durum))
                return;

            // Geçmiş eskiden yeniye sıralıdır.
            var history = await _ticimaxService.GetOrderStatusHistoryAsync(companyId, order.ID, cancellationToken);
            var previous = history.LastOrDefault(log => !claimStatuses.Contains(log.Durum))
                ?? throw AppErrors.TicimaxPreviousOrderStatusNotFound;

            await _ticimaxService.SetReturnStatusAsync(companyId, order, previous.Durum, cancellationToken);
        }

        private async Task<WebSiparis> FindOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken) =>
            await _ticimaxService.FindOrderAsync(companyId, new TicimaxOrderQuery(OrderNumber: orderNumber), cancellationToken)
            ?? throw AppErrors.TicimaxOrderNotFoundInApi;

        private static OrderReturnStatusOption ToOption(WebSiparisDurumlari status, bool isReturnStatus) =>
            new(ToCode(status), TicimaxOrderStatusNames.All[status], isReturnStatus);

        private static string ToCode(WebSiparisDurumlari status) =>
            ((int)status).ToString(CultureInfo.InvariantCulture);

        private static WebSiparisDurumlari? ParseOrNull(string? code) =>
            int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            && Enum.IsDefined(typeof(WebSiparisDurumlari), value)
                ? (WebSiparisDurumlari)value
                : null;
    }
}
