#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;

namespace Extension.Persistance.Concretes.Services.OrderTracking
{
    /// <summary>
    /// <see cref="IOrderReturnStatusService"/> implementasyonu. Sağlayıcılar DI'dan toplanır; yeni site bu sınıf
    /// değişmeden eklenir.
    /// </summary>
    public sealed class OrderReturnStatusService : IOrderReturnStatusService
    {
        private readonly IOrderReturnStatusRuleReader _ruleReader;
        private readonly IReadOnlyDictionary<string, IOrderReturnStatusProvider> _providers;

        public OrderReturnStatusService(
            IOrderReturnStatusRuleReader ruleReader,
            IEnumerable<IOrderReturnStatusProvider> providers)
        {
            _ruleReader = ruleReader;
            _providers = providers.ToDictionary(
                p => OrderTrackingProviderCodes.Normalize(p.ProviderCode),
                StringComparer.Ordinal);
        }

        /// <inheritdoc />
        public IReadOnlyList<OrderReturnStatusOption> GetStatuses(string extensionCode) =>
            FindProvider(extensionCode)?.Statuses ?? [];

        /// <inheritdoc />
        public OrderReturnStatusRule? GetSuggestedRule(string extensionCode) =>
            FindProvider(extensionCode)?.SuggestedRule;

        /// <inheritdoc />
        public async Task MarkRequestedAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            bool isFullReturn,
            CancellationToken cancellationToken = default)
        {
            if (FindProvider(extensionCode) is not { } provider)
                return;

            var rule = await _ruleReader.GetAsync(companyId, extensionCode, cancellationToken);
            if (rule is { IsEnabled: true })
                await provider.MarkRequestedAsync(companyId, orderNumber, rule, isFullReturn, cancellationToken);
        }

        /// <inheritdoc />
        public async Task MarkDecidedAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            bool isApproved,
            CancellationToken cancellationToken = default)
        {
            if (FindProvider(extensionCode) is not { } provider)
                return;

            var rule = await _ruleReader.GetAsync(companyId, extensionCode, cancellationToken);
            if (rule is { IsEnabled: true })
                await provider.MarkDecidedAsync(companyId, orderNumber, rule, isApproved, cancellationToken);
        }

        /// <inheritdoc />
        public async Task RestoreAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            if (FindProvider(extensionCode) is not { } provider)
                return;

            var rule = await _ruleReader.GetAsync(companyId, extensionCode, cancellationToken);
            if (rule is not null)
                await provider.RestoreAsync(companyId, orderNumber, rule, cancellationToken);
        }

        private IOrderReturnStatusProvider? FindProvider(string extensionCode) =>
            _providers.GetValueOrDefault(OrderTrackingProviderCodes.Normalize(extensionCode));
    }
}
