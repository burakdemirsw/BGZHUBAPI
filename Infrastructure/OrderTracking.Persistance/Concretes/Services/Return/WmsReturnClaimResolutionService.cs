using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimResolutionService : IWmsReturnClaimResolutionService
    {
        /// <summary>Ekranda uyarı olarak gösterilir; daha fazlası okunmaz.</summary>
        private const int MaxPendingActions = 200;

        private readonly WmsHubDbContext _context;
        private readonly IWmsReturnClaimPolicyService _policyService;
        private readonly IWmsReturnClaimExchangeService _exchangeService;
        private readonly IWmsReturnClaimGiftVoucherService _giftVoucherService;
        private readonly IWmsReturnClaimPhotoService _photoService;
        private readonly ICompanyAccessService _companyAccessService;

        public WmsReturnClaimResolutionService(
            WmsHubDbContext context,
            IWmsReturnClaimPolicyService policyService,
            IWmsReturnClaimExchangeService exchangeService,
            IWmsReturnClaimGiftVoucherService giftVoucherService,
            IWmsReturnClaimPhotoService photoService,
            ICompanyAccessService companyAccessService)
        {
            _context = context;
            _policyService = policyService;
            _exchangeService = exchangeService;
            _giftVoucherService = giftVoucherService;
            _photoService = photoService;
            _companyAccessService = companyAccessService;
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimOptionsResponse> GetOptionsAsync(
            Guid companyId,
            Guid extensionId,
            CancellationToken cancellationToken = default)
        {
            var policy = await _policyService.ReadAsync(companyId, cancellationToken);
            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);

            return new WmsReturnClaimOptionsResponse(
                policy.IsExchangeEnabled && extensionCode is not null && _exchangeService.IsSupported(extensionCode),
                policy.IsGiftVoucherEnabled,
                policy.GiftVoucherBonusPercent,
                policy.GiftVoucherValidDays,
                policy.IsPhotoEnabled,
                policy.IsPhotoRequired,
                policy.PhotoReasonCodes,
                WmsReturnClaimPhotoService.MaxPhotosPerLine);
        }

        /// <inheritdoc />
        public async Task<WmsReturnClaimResolutionResponse> GetAsync(
            Guid userId,
            WmsReturnClaimResolutionRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var claim = await _context.FindReturnClaimAsync(request.CompanyId, request.ClaimNumber, cancellationToken);
            var lines = await _context.Set<WmsReturnClaimLine>().AsNoTracking()
                .Where(l => l.ClaimHeaderId == claim.Id)
                .OrderBy(l => l.SortOrder)
                .ToListAsync(cancellationToken);
            var policy = await _policyService.ReadAsync(claim.CompanyId, cancellationToken);
            var photos = await _photoService.GetUrlsAsync(claim.Id, cancellationToken);

            decimal? totalAmount = lines.Count > 0 && lines.All(l => l.UnitPrice.HasValue)
                ? lines.Sum(l => l.UnitPrice!.Value * l.Quantity)
                : null;

            return new WmsReturnClaimResolutionResponse(
                claim.ApprovalRuleName,
                totalAmount,
                _exchangeService.CanCreateOrder(claim.ExtensionCode) && lines.All(l => l.ExchangeVariantId is not null),
                claim.ExchangeOrderNumber,
                claim.ExchangeOrderDate,
                _giftVoucherService.IsSupported(claim.ExtensionCode),
                totalAmount is { } amount ? _giftVoucherService.CalculateAmount(amount, policy.GiftVoucherBonusPercent) : null,
                policy.GiftVoucherBonusPercent,
                claim.GiftVoucherCode,
                claim.GiftVoucherAmount,
                claim.GiftVoucherDate,
                await _context.IsReturnClaimSmsEnabledAsync(claim.CompanyId, WmsReturnClaimSmsType.Approved, cancellationToken),
                await _context.IsReturnClaimSmsEnabledAsync(claim.CompanyId, WmsReturnClaimSmsType.Rejected, cancellationToken),
                lines.Select(l => new WmsReturnClaimResolutionLineResponse(
                        l.Id,
                        l.ItemDescription,
                        l.VariantDescription,
                        l.UnitPrice,
                        l.Quantity,
                        l.ExchangeVariantDescription,
                        photos[l.Id].ToList()))
                    .ToList());
        }

        /// <inheritdoc />
        public async Task<List<WmsReturnClaimPendingActionResponse>> GetPendingActionsAsync(
            Guid userId,
            WmsReturnClaimPendingActionRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var policy = await _context.Set<WmsReturnClaimPolicy>().AsNoTracking()
                .Where(p => p.CompanyId == request.CompanyId)
                .Select(p => new { p.IsExchangeEnabled, p.IsGiftVoucherEnabled, p.CreatedDate })
                .FirstOrDefaultAsync(cancellationToken);
            if (policy is not { IsExchangeEnabled: true } and not { IsGiftVoucherEnabled: true })
                return [];

            // Kurallardan önceki talepleri mağaza kendi yöntemiyle sonuçlandırmıştır; bekleyen sayılmaz.
            return await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == request.CompanyId
                    && c.StatusCode == WmsReturnClaimStatusCodes.Accepted
                    && c.CreatedDate >= policy.CreatedDate
                    && ((policy.IsExchangeEnabled
                            && c.AfterReturnActionCode == WmsReturnClaimActionCodes.Exchange
                            && c.ExchangeOrderNumber == null)
                        || (policy.IsGiftVoucherEnabled
                            && c.AfterReturnActionCode == WmsReturnClaimActionCodes.GiftVoucher
                            && c.GiftVoucherCode == null)))
                .OrderBy(c => c.DecidedDate)
                .Take(MaxPendingActions)
                .Select(c => new WmsReturnClaimPendingActionResponse(
                    c.Id, c.ClaimNumber, c.OrderNumber, c.AfterReturnActionCode!, c.DecidedDate))
                .ToListAsync(cancellationToken);
        }
    }
}
