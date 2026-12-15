using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;

namespace Wms.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Talep akışının başka uygulamalara açılan yüzü: müşteri panelinin kullandığı servisleri birleştirir, kendi kuralı yoktur.
    /// </summary>
    public sealed class WmsOrderReturnRequestService : IOrderReturnRequestService
    {
        private const string NothingLeftReason = "Siparişte iade talebi açılabilecek ürün kalmadı.";
        private const string ReasonRequiredReason = "Seçtiğiniz her ürün için iade nedenini belirtin.";
        private const string ActionRequiredReason = "İade edilen ürün için ne yapılmasını istediğinizi seçin.";
        private const string ActionNotOfferedReason = "Seçtiğiniz işlem için buradan talep açılamıyor; mağazayla iletişime geçebilirsiniz.";

        /// <summary>Talep kurallarının hataları (<see cref="WmsErrors"/>); yazıları müşteriye göredir.</summary>
        private const string RuleErrorPrefix = "WMS_RETURNCLAIM_";

        private readonly IOrderTrackingService _orderTrackingService;
        private readonly IOrderTrackingSiteSelectionService _siteSelectionService;
        private readonly IWmsReturnCatalogService _catalogService;
        private readonly IWmsReturnClaimResolutionService _resolutionService;
        private readonly IWmsReturnClaimExchangeService _exchangeService;
        private readonly IWmsReturnClaimService _returnClaimService;

        public WmsOrderReturnRequestService(
            IOrderTrackingService orderTrackingService,
            IOrderTrackingSiteSelectionService siteSelectionService,
            IWmsReturnCatalogService catalogService,
            IWmsReturnClaimResolutionService resolutionService,
            IWmsReturnClaimExchangeService exchangeService,
            IWmsReturnClaimService returnClaimService)
        {
            _orderTrackingService = orderTrackingService;
            _siteSelectionService = siteSelectionService;
            _catalogService = catalogService;
            _resolutionService = resolutionService;
            _exchangeService = exchangeService;
            _returnClaimService = returnClaimService;
        }

        /// <inheritdoc />
        public async Task<OrderReturnFormResult> GetFormAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            await _siteSelectionService.EnsureInUseAsync(companyId, extensionId, cancellationToken);

            var order = await _orderTrackingService.GetOrderDetailAsync(companyId, extensionId, orderNumber, cancellationToken);
            if (!order.CanRequestReturn)
                return new OrderReturnFormResult(null, order.ReturnBlockReasons);

            var lines = order.Items
                .Where(i => i.ReturnableQuantity > 0)
                .Select(i => new OrderReturnFormLine(
                    i.LineId, i.ProductName, i.Options.Count == 0 ? null : string.Join(" / ", i.Options), i.ReturnableQuantity, i.ImageUrl))
                .ToList();
            if (lines.Count == 0)
                return new OrderReturnFormResult(null, [NothingLeftReason]);

            var options = await _resolutionService.GetOptionsAsync(companyId, extensionId, cancellationToken);
            var reasons = await _catalogService.GetReturnReasonsAsync(companyId, cancellationToken);
            var actions = await _catalogService.GetAfterReturnActionsAsync(cancellationToken);
            var cargoCompanies = await _returnClaimService.GetCargoCompaniesAsync(companyId, cancellationToken);
            var instructions = await _catalogService.GetBeforeClaimInstructionsAsync(companyId, cancellationToken);

            return new OrderReturnFormResult(
                new OrderReturnForm(
                    order.OrderNumber,
                    lines,
                    reasons.Select(r => new OrderReturnFormReason(r.ReturnCode, r.ReturnReasonDescription, IsPhotoAsked(options, r.ReturnCode))).ToList(),
                    actions.Where(a => IsActionAvailable(a.ActionCode, order.PaymentTypeCode, options)).Select(a => ToAction(a, options)).ToList(),
                    cargoCompanies.Select(c => new OrderReturnFormCargo(c.CargoExtensionId, c.Name)).ToList(),
                    instructions.Select(i => i.Content).Where(c => !string.IsNullOrWhiteSpace(c)).ToList(),
                    options.IsPhotoEnabled,
                    options.IsPhotoRequired,
                    options.MaxPhotosPerLine),
                []);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderReturnVariantOptions>> GetVariantsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default)
        {
            await _siteSelectionService.EnsureInUseAsync(companyId, extensionId, cancellationToken);

            var lines = await RunRulesAsync(() => _exchangeService.GetOptionsAsync(companyId, extensionId, orderNumber, lineIds, cancellationToken));
            return lines
                .Select(l => new OrderReturnVariantOptions(
                    l.LineId,
                    l.Variants.Select(v => new OrderReturnVariant(v.VariantId, v.Description, v.MaxQuantity, v.IsSameVariant)).ToList()))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<OrderReturnResult> CreateAsync(
            Guid companyId,
            Guid extensionId,
            OrderReturnRequest request,
            CancellationToken cancellationToken = default)
        {
            await _siteSelectionService.EnsureInUseAsync(companyId, extensionId, cancellationToken);
            await EnsureReasonsAsync(companyId, request, cancellationToken);

            var actions = await _catalogService.GetAfterReturnActionsAsync(cancellationToken);
            var action = actions.FirstOrDefault(a => string.Equals(a.ActionCode, request.ActionCode, StringComparison.OrdinalIgnoreCase));
            if (action is null && actions.Count > 0)
                throw AppErrors.OrderReturnRejected(ActionRequiredReason);
            if (IsCode(action?.ActionCode, WmsReturnClaimActionCodes.Exchange) ? !request.IsExchangeAllowed : !request.IsReturnAllowed)
                throw AppErrors.OrderReturnRejected(ActionNotOfferedReason);

            var cargoId = request.CargoId
                ?? (await _returnClaimService.GetCargoCompaniesAsync(companyId, cancellationToken)).FirstOrDefault()?.CargoExtensionId;
            var reasonCodes = request.Lines.Select(l => l.ReasonCode).Distinct().ToList();

            var result = await RunRulesAsync(() => _returnClaimService.CreateAsync(
                companyId,
                extensionId,
                request.OrderNumber,
                new CreateWmsReturnClaimRequest(
                    companyId,
                    extensionId,
                    request.OrderNumber,
                    request.Lines
                        .Select(l => new CreateWmsReturnClaimLineRequest(
                            l.Quantity,
                            l.ReasonCode,
                            ExternalClaimLineId: l.LineId,
                            ExchangeVariantId: l.VariantId,
                            Photos: l.Photos?.ToList()))
                        .ToList(),
                    ReturnReasonCode: reasonCodes.Count == 1 ? reasonCodes[0] : null,
                    AfterReturnActionCode: action?.ActionCode,
                    CargoExtensionId: cargoId,
                    CustomerNote: request.Note,
                    Iban: request.Iban,
                    IbanAccountDescription: request.IbanOwner),
                request.CreatedIp,
                cancellationToken));

            return new OrderReturnResult(
                result.ReturnCode,
                action?.ActionDescription,
                result.CargoCompanyName,
                result.CargoCustomerNo,
                result.CargoAccountTitle,
                result.Cargo?.Cargo.CargoReferenceId,
                result.ValidUntil,
                result.IsApproved);
        }

        /// <summary>Kurala takılan talebin nedeni, çağıranın müşteriye gösterebileceği tek hataya çevrilir.</summary>
        private static async Task<T> RunRulesAsync<T>(Func<Task<T>> run)
        {
            try
            {
                return await run();
            }
            catch (AppException ex) when (ex.StatusCode < 500 && ex.ErrorCode?.StartsWith(RuleErrorPrefix, StringComparison.Ordinal) == true)
            {
                throw AppErrors.OrderReturnRejected(ex.Message);
            }
        }

        /// <summary>Şirketin iade nedenleri tanımlıysa her ürünün nedeni bunlardan biri olmalıdır.</summary>
        private async Task EnsureReasonsAsync(Guid companyId, OrderReturnRequest request, CancellationToken cancellationToken)
        {
            var codes = (await _catalogService.GetReturnReasonsAsync(companyId, cancellationToken))
                .Select(r => r.ReturnCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (codes.Count > 0 && request.Lines.Any(l => l.ReasonCode is null || !codes.Contains(l.ReasonCode)))
                throw AppErrors.OrderReturnRejected(ReasonRequiredReason);
        }

        /// <summary>
        /// Müşteri panelindeki kural: kartla ödenen siparişte hesaba iade sunulmaz; diğerlerinde para yalnız hesaba iade edilir.
        /// Şirketin açtığı değişim ve hediye çeki para iadesi olmadığı için her siparişte sunulur.
        /// </summary>
        private static bool IsActionAvailable(string actionCode, string? paymentTypeCode, WmsReturnClaimOptionsResponse options)
        {
            if (paymentTypeCode == OrderTrackingPaymentTypeCodes.CreditCard)
                return !IsCode(actionCode, WmsReturnClaimActionCodes.Bank);

            return IsCode(actionCode, WmsReturnClaimActionCodes.Bank)
                || (options.IsExchangeEnabled && IsCode(actionCode, WmsReturnClaimActionCodes.Exchange))
                || (options.IsGiftVoucherEnabled && IsCode(actionCode, WmsReturnClaimActionCodes.GiftVoucher));
        }

        private static OrderReturnFormAction ToAction(WmsAfterReturnClaimActionOptionResponse action, WmsReturnClaimOptionsResponse options) => new(
            action.ActionCode,
            action.ActionDescription,
            NeedsIban: IsCode(action.ActionCode, WmsReturnClaimActionCodes.Bank),
            NeedsVariant: options.IsExchangeEnabled && IsCode(action.ActionCode, WmsReturnClaimActionCodes.Exchange),
            options.IsGiftVoucherEnabled && IsCode(action.ActionCode, WmsReturnClaimActionCodes.GiftVoucher) ? DescribeVoucher(options) : null,
            IsExchange: IsCode(action.ActionCode, WmsReturnClaimActionCodes.Exchange));

        private static string DescribeVoucher(WmsReturnClaimOptionsResponse options) => options.GiftVoucherBonusPercent > 0
            ? $"İade tutarından %{options.GiftVoucherBonusPercent} fazla; {options.GiftVoucherValidDays} gün geçerli."
            : $"{options.GiftVoucherValidDays} gün geçerli.";

        private static bool IsPhotoAsked(WmsReturnClaimOptionsResponse options, string reasonCode) =>
            options.IsPhotoEnabled
            && (options.PhotoReasonCodes.Count == 0 || options.PhotoReasonCodes.Contains(reasonCode, StringComparer.OrdinalIgnoreCase));

        private static bool IsCode(string? value, string code) => string.Equals(value, code, StringComparison.OrdinalIgnoreCase);
    }
}
