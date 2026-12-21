using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimExchangeService : IWmsReturnClaimExchangeService
    {
        /// <summary>WmsReturnClaims.ExchangeOrderNumber kolonunun uzunluğu.</summary>
        private const int MaxOrderNumberLength = 100;

        private readonly WmsHubDbContext _context;
        private readonly IWmsReturnClaimPolicyService _policyService;
        private readonly IOrderTrackingService _orderTrackingService;
        private readonly ICompanyAccessService _companyAccessService;
        private readonly Dictionary<string, IOrderExchangeProvider> _providers;

        public WmsReturnClaimExchangeService(
            WmsHubDbContext context,
            IWmsReturnClaimPolicyService policyService,
            IOrderTrackingService orderTrackingService,
            ICompanyAccessService companyAccessService,
            IEnumerable<IOrderExchangeProvider> providers)
        {
            _context = context;
            _policyService = policyService;
            _orderTrackingService = orderTrackingService;
            _companyAccessService = companyAccessService;
            // Kod Normalize ile eşlenir: ikas'ın kayıtlı kodu "İkas"tır, OrdinalIgnoreCase "İ"yi "i" saymaz.
            _providers = providers.ToDictionary(p => OrderTrackingProviderCodes.Normalize(p.ProviderCode), StringComparer.Ordinal);
        }

        /// <inheritdoc />
        public bool IsSupported(string extensionCode) => FindProvider(extensionCode) is not null;

        /// <inheritdoc />
        public bool CanCreateOrder(string extensionCode) =>
            FindProvider(extensionCode) is { CanCreateOrder: true };

        /// <inheritdoc />
        public async Task<List<WmsExchangeLineOptionsResponse>> GetOptionsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default)
        {
            if (lineIds is null || lineIds.Count == 0)
                return [];

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);
            if (FindProvider(extensionCode) is not { } provider
                || !(await _policyService.ReadAsync(companyId, cancellationToken)).IsExchangeEnabled)
                return [];

            // Adet siparişte iade edilebilecek kadarla sınırlanır; müşteriye mağazanın stok sayısı gösterilmez.
            var order = await _orderTrackingService.GetOrderDetailAsync(companyId, extensionId, orderNumber, cancellationToken);
            var returnable = order.Items
                .Where(i => i.ReturnableQuantity > 0 && lineIds.Contains(i.LineId))
                .GroupBy(i => i.LineId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().ReturnableQuantity, StringComparer.Ordinal);
            if (returnable.Count == 0)
                return [];

            var options = await provider.GetOptionsAsync(companyId, order.OrderNumber, returnable.Keys, cancellationToken);
            return options
                .Where(line => returnable.ContainsKey(line.LineId))
                .Select(line => new WmsExchangeLineOptionsResponse(
                    line.LineId,
                    line.Variants
                        .Select(v => new WmsExchangeVariantResponse(
                            v.VariantId,
                            v.Description,
                            Math.Min(v.Stock, returnable[line.LineId]),
                            v.IsSameVariant,
                            v.ImageUrl))
                        .ToList()))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<WmsExchangeSelection>> ResolveSelectionsAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            IReadOnlyList<WmsExchangeSelectionRequest> lines,
            CancellationToken cancellationToken = default)
        {
            if (lines.FirstOrDefault(line => string.IsNullOrWhiteSpace(line.VariantId)) is { } missing)
                throw WmsErrors.ReturnClaimExchangeVariantRequired(missing.ProductName);

            var provider = FindProvider(extensionCode) ?? throw AppErrors.OrderTrackingProviderNotSupported(extensionCode);
            var options = (await provider.GetOptionsAsync(
                    companyId, orderNumber, lines.Select(l => l.LineId).Distinct().ToList(), cancellationToken))
                .ToDictionary(o => o.LineId, o => o.Variants, StringComparer.Ordinal);

            return lines.Select(line =>
            {
                var variantId = line.VariantId!.Trim();
                var variant = options.GetValueOrDefault(line.LineId)?.FirstOrDefault(v => v.VariantId == variantId);

                // Aynı beden birden çok satırda istenebilir; stok toplam adede yetmelidir.
                var requestedQuantity = lines.Where(l => l.VariantId!.Trim() == variantId).Sum(l => l.Quantity);
                return variant is null || variant.Stock < requestedQuantity
                    ? throw WmsErrors.ReturnClaimExchangeVariantUnavailable(line.ProductName)
                    : new WmsExchangeSelection(variant.VariantId, variant.Description);
            }).ToList();
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimExchangeOrderResponse> CreateOrderAsync(
            Guid userId,
            WmsReturnClaimExchangeOrderRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var claim = await _context.FindReturnClaimAsync(request.CompanyId, request.ClaimNumber, cancellationToken);
            EnsureCanHaveOrder(claim);

            return await _context.RunUnderSiteActionLockAsync(claim.Id, async () =>
            {
                await _context.Entry(claim).ReloadAsync(cancellationToken);
                EnsureCanHaveOrder(claim);

                var manualOrderNumber = request.OrderNumber?.Trim();
                if (manualOrderNumber?.Length > MaxOrderNumberLength)
                    throw WmsErrors.ReturnClaimExchangeOrderInvalid("Sipariş numarası çok uzun.");

                var order = string.IsNullOrEmpty(manualOrderNumber)
                    ? await CreateSiteOrderAsync(claim, cancellationToken)
                    : new OrderExchangeOrderResult(manualOrderNumber, IsExisting: false);

                // Sipariş sitede açıldı; personel sayfayı kapatsa da numarası talebe yazılır.
                var now = DateTime.UtcNow;
                claim.ExchangeOrderNumber = order.OrderNumber;
                claim.ExchangeOrderDate = now;
                claim.UpdatedDate = now;
                await _context.SaveChangesAsync(CancellationToken.None);

                return new WmsReturnClaimExchangeOrderResponse(order.OrderNumber, now, order.IsExisting);
            }, cancellationToken);
        }

        private async Task<OrderExchangeOrderResult> CreateSiteOrderAsync(WmsReturnClaim claim, CancellationToken cancellationToken)
        {
            if (FindProvider(claim.ExtensionCode) is not { CanCreateOrder: true } provider)
                throw WmsErrors.ReturnClaimExchangeOrderInvalid(
                    "Bu sitede sipariş buradan açılamıyor. Siparişi sitenizin panelinden açıp numarasını yazın.");

            var lines = await _context.Set<WmsReturnClaimLine>().AsNoTracking()
                .Where(l => l.ClaimHeaderId == claim.Id)
                .OrderBy(l => l.SortOrder)
                .Select(l => new { l.ExternalClaimLineId, l.ExchangeVariantId, l.Quantity })
                .ToListAsync(cancellationToken);
            if (lines.Count == 0 || lines.Any(l => l.ExternalClaimLineId == null || l.ExchangeVariantId == null))
                throw WmsErrors.ReturnClaimExchangeOrderInvalid(
                    "Müşteri yerine istediği ürünü seçmemiş. Siparişi sitenizin panelinden açıp numarasını yazın.");

            return await provider.CreateOrderAsync(
                claim.CompanyId,
                new OrderExchangeOrderRequest(
                    claim.OrderNumber,
                    claim.ClaimNumber,
                    lines.Select(l => new OrderExchangeOrderLine(l.ExternalClaimLineId!, l.ExchangeVariantId!, l.Quantity)).ToList()),
                cancellationToken);
        }

        private IOrderExchangeProvider FindProvider(string extensionCode) =>
            _providers.GetValueOrDefault(OrderTrackingProviderCodes.Normalize(extensionCode));

        private static void EnsureCanHaveOrder(WmsReturnClaim claim)
        {
            if (!string.Equals(claim.AfterReturnActionCode, WmsReturnClaimActionCodes.Exchange, StringComparison.OrdinalIgnoreCase))
                throw WmsErrors.ReturnClaimExchangeOrderInvalid("Müşteri bu talepte değişim istemedi.");
            if (claim.StatusCode != WmsReturnClaimStatusCodes.Accepted)
                throw WmsErrors.ReturnClaimNotApproved;
            if (claim.ExchangeOrderNumber is not null)
                throw WmsErrors.ReturnClaimExchangeOrderInvalid(
                    $"Bu talebin değişim siparişi zaten var: {claim.ExchangeOrderNumber}.");
        }
    }
}
