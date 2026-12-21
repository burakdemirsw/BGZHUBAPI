using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimGiftVoucherService : IWmsReturnClaimGiftVoucherService
    {
        /// <summary>WmsReturnClaims.GiftVoucherCode kolonunun uzunluğu.</summary>
        private const int MaxCodeLength = 100;

        /// <summary>Son kullanma günü Türkiye saatine göre hesaplanır (yaz / kış farkı yok).</summary>
        private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        private readonly WmsHubDbContext _context;
        private readonly IWmsReturnClaimPolicyService _policyService;
        private readonly IOrderTrackingService _orderTrackingService;
        private readonly ICompanyAccessService _companyAccessService;
        private readonly Dictionary<string, IOrderGiftVoucherProvider> _providers;

        public WmsReturnClaimGiftVoucherService(
            WmsHubDbContext context,
            IWmsReturnClaimPolicyService policyService,
            IOrderTrackingService orderTrackingService,
            ICompanyAccessService companyAccessService,
            IEnumerable<IOrderGiftVoucherProvider> providers)
        {
            _context = context;
            _policyService = policyService;
            _orderTrackingService = orderTrackingService;
            _companyAccessService = companyAccessService;
            // Kod Normalize ile eşlenir: ikas'ın kayıtlı kodu "İkas"tır, OrdinalIgnoreCase "İ"yi "i" saymaz.
            _providers = providers.ToDictionary(p => OrderTrackingProviderCodes.Normalize(p.ProviderCode), StringComparer.Ordinal);
        }

        /// <inheritdoc />
        public bool IsSupported(string extensionCode) => _providers.ContainsKey(OrderTrackingProviderCodes.Normalize(extensionCode));

        /// <inheritdoc />
        public decimal CalculateAmount(decimal refundAmount, int bonusPercent) =>
            Math.Round(refundAmount * (100 + bonusPercent) / 100m, 2, MidpointRounding.AwayFromZero);

        /// <inheritdoc />
        public async Task<WmsReturnClaimGiftVoucherResponse> CreateAsync(
            Guid userId,
            WmsReturnClaimGiftVoucherRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            var claim = await _context.FindReturnClaimAsync(request.CompanyId, request.ClaimNumber, cancellationToken);
            EnsureCanHaveVoucher(claim);

            var policy = await _policyService.ReadAsync(claim.CompanyId, cancellationToken);
            var amount = request.Amount is { } requested
                ? Math.Round(requested, 2, MidpointRounding.AwayFromZero)
                : await CalculateClaimAmountAsync(claim, policy.GiftVoucherBonusPercent, cancellationToken);
            if (amount <= 0)
                throw WmsErrors.ReturnClaimGiftVoucherInvalid("Hediye çekinin tutarını yazın.");

            // Mağazanın kendi panelinden açtığı çekin süresi bilinmez.
            var manualCode = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
            if (manualCode?.Length > MaxCodeLength)
                throw WmsErrors.ReturnClaimGiftVoucherInvalid("Hediye çeki kodu çok uzun.");
            DateTime? validUntil = manualCode is null
                ? (DateTime.UtcNow + TurkeyOffset).Date.AddDays(policy.GiftVoucherValidDays)
                : null;

            var voucher = await _context.RunUnderSiteActionLockAsync(claim.Id, async () =>
            {
                await _context.Entry(claim).ReloadAsync(cancellationToken);
                EnsureCanHaveVoucher(claim);

                var created = validUntil is { } lastDay
                    ? await CreateSiteVoucherAsync(claim, amount, lastDay, cancellationToken)
                    : new OrderGiftVoucherResult(manualCode!, amount);

                // Çek sitede açıldı; personel sayfayı kapatsa da kodu talebe yazılır.
                var now = DateTime.UtcNow;
                claim.GiftVoucherCode = created.Code;
                claim.GiftVoucherAmount = created.Amount;
                claim.GiftVoucherDate = now;
                claim.UpdatedDate = now;
                await _context.SaveChangesAsync(CancellationToken.None);
                return created;
            }, cancellationToken);

            var (maskedPhone, smsError) = request.IsSendSms
                ? await TrySendSmsAsync(claim, voucher, validUntil, CancellationToken.None)
                : (null, null);

            return new WmsReturnClaimGiftVoucherResponse(
                voucher.Code, voucher.Amount, validUntil, maskedPhone is not null, maskedPhone, smsError);
        }

        private async Task<OrderGiftVoucherResult> CreateSiteVoucherAsync(
            WmsReturnClaim claim,
            decimal amount,
            DateTime validUntil,
            CancellationToken cancellationToken)
        {
            if (!_providers.TryGetValue(OrderTrackingProviderCodes.Normalize(claim.ExtensionCode), out var provider))
                throw WmsErrors.ReturnClaimGiftVoucherInvalid(
                    "Bu sitede hediye çeki buradan açılamıyor. Çeki sitenizin panelinden açıp kodunu yazın.");

            return await provider.CreateAsync(
                claim.CompanyId, new OrderGiftVoucherRequest(claim.OrderNumber, amount, validUntil), cancellationToken);
        }

        private async Task<decimal> CalculateClaimAmountAsync(
            WmsReturnClaim claim,
            int bonusPercent,
            CancellationToken cancellationToken)
        {
            var refundAmount = await _context.Set<WmsReturnClaimLine>().AsNoTracking()
                .Where(l => l.ClaimHeaderId == claim.Id)
                .SumAsync(l => (l.UnitPrice ?? 0) * l.Quantity, cancellationToken);
            return CalculateAmount(refundAmount, bonusPercent);
        }

        private async Task<(string? MaskedPhone, string? Error)> TrySendSmsAsync(
            WmsReturnClaim claim,
            OrderGiftVoucherResult voucher,
            DateTime? validUntil,
            CancellationToken cancellationToken)
        {
            try
            {
                var brandName = await _context.ResolveBrandNameAsync(claim.CompanyId, cancellationToken);
                var smsProviderCode = await _context.ResolveOrderTrackingSettingAsync(
                    claim.CompanyId, WmsOrderTrackingSettingKeys.SmsExtensionCode, cancellationToken);
                var extensionId = await _context.ResolveExtensionIdAsync(claim.ExtensionCode, cancellationToken);

                var message = WmsReturnClaimSmsDefaults.GiftVoucher
                    .Replace("{brandName}", brandName)
                    .Replace("{claimNumber}", claim.ClaimNumber)
                    .Replace("{amount}", voucher.Amount.ToString("N2", Turkish))
                    .Replace("{code}", voucher.Code);
                if (validUntil is { } lastDay)
                    message += WmsReturnClaimSmsDefaults.GiftVoucherValidUntil
                        .Replace("{date}", lastDay.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));

                var maskedPhone = await _orderTrackingService.SendOrderSmsAsync(
                    claim.CompanyId, extensionId, claim.OrderNumber, message, smsProviderCode, cancellationToken);
                return (maskedPhone, null);
            }
            catch (Exception ex)
            {
                // Çek açıldı ve talebe yazıldı; kodu personel müşteriye kendisi iletebilir.
                return (null, ex.Message);
            }
        }

        private static void EnsureCanHaveVoucher(WmsReturnClaim claim)
        {
            if (!string.Equals(claim.AfterReturnActionCode, WmsReturnClaimActionCodes.GiftVoucher, StringComparison.OrdinalIgnoreCase))
                throw WmsErrors.ReturnClaimGiftVoucherInvalid("Müşteri bu talepte hediye çeki istemedi.");
            if (claim.StatusCode != WmsReturnClaimStatusCodes.Accepted)
                throw WmsErrors.ReturnClaimNotApproved;
            if (claim.GiftVoucherCode is not null)
                throw WmsErrors.ReturnClaimGiftVoucherInvalid($"Bu talebin hediye çeki zaten var: {claim.GiftVoucherCode}.");
        }
    }
}
