using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <inheritdoc />
public class StorefrontReturnService(
    IOrderReturnRequestService returnRequestService,
    IOrderTrackingSiteSelectionService siteSelectionService,
    IStorefrontReferenceRepository referenceRepository,
    ISubscriptionOverviewService subscriptionService,
    ILogger<StorefrontReturnService> logger) : IStorefrontReturnService
{
    private const int MaxLines = 50;
    private const int MaxNoteLength = 500;
    private const int MaxIbanOwnerLength = 200;

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget)
        => widget is { IsOrderStatusEnabled: true } && (widget.IsOrderReturnEnabled || widget.IsOrderExchangeEnabled);

    /// <inheritdoc />
    public async Task<string?> FindBlockAsync(Guid userId, Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var extension = await referenceRepository.GetEnabledExtensionAsync(companyExtensionId, cancellationToken);
        // Uygulama o altyapıda çalışmıyorsa lisansı almak sorunu çözmez; önce o söylenir.
        if (extension is not null && !OrderTrackingProviderCodes.IsSupported(extension.Code))
            return StorefrontCodes.OrderReturnBlocks.Platform;
        if (!await subscriptionService.CanUseAppAsync(userId, AppCodes.OrderTracking, cancellationToken))
            return StorefrontCodes.OrderReturnBlocks.App;
        // Şirkette kapatılmış siteyle ayar zaten kaydedilemez; burada ayrıca neden yazılmaz.
        if (extension is null)
            return null;

        var selection = await siteSelectionService.GetAsync(companyId, cancellationToken);
        return selection.Includes(extension.Code) ? null : StorefrontCodes.OrderReturnBlocks.Site;
    }

    /// <inheritdoc />
    public async Task EnsureCanEnableAsync(Guid userId, Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        switch (await FindBlockAsync(userId, companyId, companyExtensionId, cancellationToken))
        {
            case StorefrontCodes.OrderReturnBlocks.Platform:
                throw StorefrontErrors.OrderReturnNotSupported;
            case StorefrontCodes.OrderReturnBlocks.App:
                throw StorefrontErrors.OrderReturnAppRequired;
            case StorefrontCodes.OrderReturnBlocks.Site:
                throw StorefrontErrors.OrderReturnSiteNotInUse;
        }
    }

    /// <inheritdoc />
    public async Task<StorefrontReturnForm> GetFormAsync(StorefrontWidget widget, string orderNumber, CancellationToken cancellationToken = default)
    {
        var (form, blockReasons) = await RunAsync(
            widget,
            extensionId => returnRequestService.GetFormAsync(widget.CompanyId, extensionId, orderNumber, cancellationToken),
            cancellationToken);
        if (form is null)
            return new StorefrontReturnForm(null, blockReasons.Count > 0 ? blockReasons : [StorefrontErrors.OrderReturnUnavailable.Message]);

        // Mağazanın kapattığı türün işlemleri sunulmaz. Şirket işlem tanımlamadıysa talep iadedir.
        var actions = form.Actions.Where(a => StorefrontReturnKinds.Allows(widget, a.IsExchange)).ToList();
        if (form.Actions.Count > 0 ? actions.Count == 0 : !widget.IsOrderReturnEnabled)
            return new StorefrontReturnForm(
                null, [$"Bu sipariş için sohbetten {StorefrontReturnKinds.Name(widget)} talebi açılamıyor; mağazayla iletişime geçebilirsiniz."]);

        return new StorefrontReturnForm(ToCard(form, actions, widget), []);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontReturnLineVariants>> GetVariantsAsync(
        StorefrontWidget widget, string orderNumber, IReadOnlyCollection<string> lineIds, CancellationToken cancellationToken = default)
    {
        // Beden / renk yalnız değişimde seçilir.
        if (!widget.IsOrderExchangeEnabled)
            throw StorefrontErrors.OrderReturnUnavailable;
        if (lineIds.Count is 0 or > MaxLines)
            throw StorefrontErrors.OrderReturnLinesRequired;

        var lines = await RunAsync(
            widget,
            extensionId => returnRequestService.GetVariantsAsync(widget.CompanyId, extensionId, orderNumber, lineIds, cancellationToken),
            cancellationToken);
        return lines
            .Select(l => new StorefrontReturnLineVariants(
                l.LineId, l.Variants.Select(v => new StorefrontReturnVariant(v.VariantId, v.Name, v.MaxQuantity, v.IsSame)).ToList()))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> CreateAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontReturnRequest request, CancellationToken cancellationToken = default)
    {
        var input = request.Input;
        var lines = ReadLines(input, request.Products);
        var note = CheckLength("Açıklama", input.Note, MaxNoteLength);
        var ibanOwner = CheckLength("Hesap sahibi", input.IbanOwner, MaxIbanOwnerLength);

        // Talep geri alınmaz: ziyaretçi sayfayı kapatsa da kargo, SMS ve mağaza bildirimi tamamlanır.
        var result = await RunAsync(
            widget,
            extensionId => returnRequestService.CreateAsync(
                widget.CompanyId,
                extensionId,
                new OrderReturnRequest(
                    request.OrderNumber,
                    lines.Select(l => new OrderReturnRequestLine(l.Product.LineId, l.Input.Quantity, Clean(l.Input.ReasonCode), Clean(l.Input.VariantId), l.Input.Photos)).ToList(),
                    Clean(input.ActionCode),
                    input.CargoId,
                    note,
                    Clean(input.Iban),
                    ibanOwner,
                    request.Ip,
                    IsReturnAllowed: widget.IsOrderReturnEnabled,
                    IsExchangeAllowed: widget.IsOrderExchangeEnabled),
                CancellationToken.None),
            cancellationToken);
        logger.LogInformation("Sohbetten iade talebi açıldı. Session={SessionId}, Claim={ClaimNumber}", session.Id, result.ClaimNumber);

        return new StorefrontActionResult(
            $"{request.OrderNumber} numaralı siparişiniz için talebiniz {(result.IsApproved ? "onaylandı" : "oluşturuldu")}. Talep numaranız: {result.ClaimNumber}",
            new StorefrontReturnResultCard(
                request.OrderNumber,
                result.ClaimNumber,
                result.IsApproved,
                result.ActionName,
                lines.Select(l => new StorefrontReturnResultLine(l.Product.Name, l.Product.Options, l.Input.Quantity)).ToList(),
                result.CargoCompanyName,
                result.CargoCustomerNo,
                result.CargoAccountTitle,
                result.CargoReference,
                DateOnly.FromDateTime(StorefrontWorkingHours.ToTurkeyTime(result.ValidUntil))));
    }

    /// <summary>Sitenin eklentisini bulup işlemi yapar. Kurala takılan talebin nedeni ziyaretçiye yazılır, diğer hatalar genel mesajla.</summary>
    private async Task<T> RunAsync<T>(StorefrontWidget widget, Func<Guid, Task<T>> run, CancellationToken cancellationToken)
    {
        if (!IsEnabled(widget) || await referenceRepository.GetEnabledExtensionAsync(widget.CompanyExtensionId, cancellationToken) is not { } extension)
            throw StorefrontErrors.OrderReturnUnavailable;

        try
        {
            return await run(extension.Id);
        }
        catch (AppException ex) when (ex.ErrorCode == AppErrors.OrderTrackingSiteNotInUse.ErrorCode)
        {
            throw StorefrontErrors.OrderReturnUnavailable;
        }
        catch (AppException ex) when (ex.ErrorCode == AppErrors.OrderReturnRejectedCode)
        {
            throw StorefrontErrors.OrderReturnRejected(ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbetten iade talebi işlemi tamamlanamadı. Widget={WidgetId}", widget.Id);
            throw StorefrontErrors.OrderReturnFailed;
        }
    }

    /// <summary>Seçilen satırlar siparişin ürünleridir; adet ve kalan iade hakkı talep açılırken ayrıca denetlenir.</summary>
    private static List<(StorefrontReturnLineInput Input, StorefrontReturnProduct Product)> ReadLines(
        StorefrontReturnInput input, IReadOnlyList<StorefrontReturnProduct> products)
    {
        if (input.Lines is not { Count: > 0 and <= MaxLines } lines)
            throw StorefrontErrors.OrderReturnLinesRequired;

        return lines
            .Select(line => (line, products.FirstOrDefault(p => p.LineId == line.LineId?.Trim()) ?? throw StorefrontErrors.OrderReturnLinesRequired))
            .ToList();
    }

    private static StorefrontReturnFormCard ToCard(OrderReturnForm form, IReadOnlyList<OrderReturnFormAction> actions, StorefrontWidget widget) => new(
        form.OrderNumber,
        form.Lines.Select(l => new StorefrontReturnFormLine(
            l.LineId, l.ProductName ?? "Ürün", l.Options, l.MaxQuantity, StorefrontDomainRules.ResolveSiteUrl(l.ImageUrl, widget.AllowedDomains))).ToList(),
        form.Reasons.Select(r => new StorefrontReturnFormReason(r.Code, r.Name, r.IsPhotoAsked)).ToList(),
        actions.Select(a => new StorefrontReturnFormAction(a.Code, a.Name, a.NeedsIban, a.NeedsVariant, a.Note)).ToList(),
        form.CargoCompanies.Select(c => new StorefrontReturnFormCargo(c.Id, c.Name)).ToList(),
        form.Instructions,
        form.IsPhotoEnabled,
        form.IsPhotoRequired,
        form.MaxPhotosPerLine,
        StorefrontReturnKinds.RequestLabel(widget));

    private static string? CheckLength(string field, string? value, int maxLength)
        => Clean(value) is { } text && text.Length > maxLength ? throw StorefrontErrors.FieldTooLong(field, maxLength) : Clean(value);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
