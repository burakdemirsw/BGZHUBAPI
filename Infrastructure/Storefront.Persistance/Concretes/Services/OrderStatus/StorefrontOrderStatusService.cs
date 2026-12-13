using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.OrderLookupStatuses;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <inheritdoc />
public class StorefrontOrderStatusService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontPhoneVerificationService phoneVerification,
    IOrderTrackingOrderReader orderReader,
    StorefrontOrderGatewayResolver gatewayResolver,
    ILogger<StorefrontOrderStatusService> logger) : IStorefrontOrderStatusService
{
    /// <summary>Üyenin siparişlerinden okunan en fazla kayıt; yazılan sipariş numarası önce bunlarda aranır.</summary>
    private const int MaxReadOrders = 10;
    private const int MaxCardOrders = 3;
    private const int MaxCardLines = 5;
    private const int MaxOrderNumberLength = 50;
    /// <summary>Aynı numaraya / aynı adresten farklı sohbetler açılarak bir saatte istenebilecek en fazla kod.</summary>
    private const int MaxCodesPerPhone = 5;
    private const int MaxCodesPerIp = 20;
    private static readonly TimeSpan CodeLimitWindow = TimeSpan.FromHours(1);

    private static readonly HashSet<string> Actions = new(StringComparer.Ordinal)
    {
        StorefrontCodes.ChatActions.RequestOrderCode,
        StorefrontCodes.ChatActions.ResendOrderCode,
        StorefrontCodes.ChatActions.VerifyOrderCode,
    };

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget)
        => widget.IsOrderStatusEnabled && widget.OrderStatusSmsCompanyExtensionId is not null;

    /// <inheritdoc />
    public bool CanHandle(string action) => Actions.Contains(action);

    /// <inheritdoc />
    public async Task<StorefrontOrderStatusLookup> LookupAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, CancellationToken cancellationToken = default)
    {
        // Numarayı model yazar; okunamayan numara aramayı durdurmaz, ziyaretçi kartta düzeltir.
        var number = CleanOrderNumber(orderNumber) is { Length: <= MaxOrderNumberLength } cleaned ? cleaned : null;

        if (StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone) is { } phone)
        {
            if (number is null && await IsOrderNumberRequiredAsync(widget, cancellationToken))
                return new StorefrontOrderStatusLookup(Statuses.NeedsOrderNumber, await LookupCardAsync(widget, session, null, cancellationToken));

            return await ReadAsync(widget, session, phone, number, cancellationToken);
        }

        StorefrontChatCard card = session.PhoneCodePhone is { } pending && phoneVerification.HasPendingCode(session, pending)
            ? CodeCard(session, number)
            : await LookupCardAsync(widget, session, number, cancellationToken);
        return new StorefrontOrderStatusLookup(Statuses.NeedsVerification, card);
    }

    /// <inheritdoc />
    public async Task<StorefrontActionResult> HandleAsync(
        string action, StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request,
        StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled(widget))
            throw StorefrontErrors.OrderStatusUnavailable;

        var orderNumber = CleanOrderNumber(request.OrderNumber);
        if (orderNumber?.Length > MaxOrderNumberLength)
            throw StorefrontErrors.FieldTooLong("Sipariş numarası", MaxOrderNumberLength);

        if (action == StorefrontCodes.ChatActions.VerifyOrderCode)
        {
            await phoneVerification.VerifyAsync(session, request.Code, cancellationToken);
            // Sipariş okunamasa da doğrulama kaybolmaz; kod ikinci kez kullanılamaz.
            await sessionRepository.SaveChangesAsync();
            return ToResult(await LookupAsync(widget, session, orderNumber, cancellationToken));
        }

        // Numarasız arama yapılamayan platformda boş yere SMS gönderilmez.
        if (orderNumber is null && await IsOrderNumberRequiredAsync(widget, cancellationToken))
            throw StorefrontErrors.FieldRequired("Sipariş numarası");

        var isResend = action == StorefrontCodes.ChatActions.ResendOrderCode;
        var phone = isResend
            ? session.PhoneCodePhone ?? throw StorefrontErrors.VerificationCodeExpired
            : RequestedPhone(session, request.Phone);

        if (phoneVerification.IsVerified(session, phone))
            return ToResult(await ReadAsync(widget, session, phone, orderNumber, cancellationToken));

        if (isResend || !phoneVerification.HasPendingCode(session, phone))
            await SendCodeAsync(widget, session, phone, client, cancellationToken);

        return new StorefrontActionResult("Telefonunuza gönderilen 6 haneli kodu girin.", CodeCard(session, orderNumber));
    }

    private async Task SendCodeAsync(
        StorefrontWidget widget, StorefrontChatSession session, string phone, StorefrontClientContext client, CancellationToken cancellationToken)
    {
        var terminal = await referenceRepository.GetEnabledExtensionAsync(widget.OrderStatusSmsCompanyExtensionId!.Value, cancellationToken);
        if (terminal is null)
        {
            logger.LogWarning("Sipariş durumu kodu gönderilemiyor: seçilen SMS terminali kapalı. Widget={WidgetId}", widget.Id);
            throw StorefrontErrors.VerificationSendFailed;
        }

        await EnsureCodeLimitAsync(widget, phone, client.Ip, cancellationToken);
        await phoneVerification.SendCodeAsync(widget, session, phone, ExtensionCodeNormalizer.Normalize(terminal.Code), cancellationToken);
    }

    /// <summary>Sohbet başına sınır yeni sohbet açılarak aşılabilir; başkasının telefonuna arka arkaya SMS gönderilemesin.</summary>
    private async Task EnsureCodeLimitAsync(StorefrontWidget widget, string phone, string? ip, CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow - CodeLimitWindow;
        var recent = sessionRepository.GetWhere(
            s => s.CompanyId == widget.CompanyId && s.PhoneCodeSentCount > 0 && s.UpdatedDate >= since, tracking: false);

        if (await recent.Where(s => s.PhoneCodePhone == phone || s.VerifiedPhone == phone).SumAsync(s => s.PhoneCodeSentCount, cancellationToken) >= MaxCodesPerPhone)
            throw StorefrontErrors.VerificationHourlyLimitReached;
        if (!string.IsNullOrEmpty(ip)
            && await recent.Where(s => s.CreatedIp == ip).SumAsync(s => s.PhoneCodeSentCount, cancellationToken) >= MaxCodesPerIp)
            throw StorefrontErrors.VerificationHourlyLimitReached;
    }

    /// <summary>
    /// Doğrulanan numaranın siparişleri. Site okunamazsa hata fırlatılmaz: ziyaretçi doğrulanmıştır, karttan yeniden deneyebilir.
    /// </summary>
    private async Task<StorefrontOrderStatusLookup> ReadAsync(
        StorefrontWidget widget, StorefrontChatSession session, string phone, string? orderNumber, CancellationToken cancellationToken)
    {
        try
        {
            var orders = await FindOrdersAsync(widget, phone, orderNumber, cancellationToken);
            return orders.Count == 0
                ? new StorefrontOrderStatusLookup(Statuses.NotFound, await LookupCardAsync(widget, session, orderNumber, cancellationToken))
                : new StorefrontOrderStatusLookup(Statuses.Found, new StorefrontOrderStatusCard(orders.Select(o => ToItem(o, widget)).ToList()));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbette sipariş durumu okunamadı. Session={SessionId}", session.Id);
            return new StorefrontOrderStatusLookup(Statuses.Unavailable, await LookupCardAsync(widget, session, orderNumber, cancellationToken));
        }
    }

    /// <summary>
    /// Önce numaranın sitedeki üyesinin siparişlerine bakılır. Yazılan sipariş numarası onlarda yoksa (üye olmadan ya da başka
    /// üyelikle verilmiş sipariş) sipariş numarasıyla okunur ve yalnız teslimat telefonu doğrulanan numaraysa kabul edilir.
    /// </summary>
    private async Task<IReadOnlyList<OrderTrackingProviderOrder>> FindOrdersAsync(
        StorefrontWidget widget, string phone, string? orderNumber, CancellationToken cancellationToken)
    {
        var extension = await referenceRepository.GetEnabledExtensionAsync(widget.CompanyExtensionId, cancellationToken)
            ?? throw StorefrontErrors.OrderStatusUnavailable;

        var orders = await ReadMemberOrdersAsync(widget, extension.Id, phone, cancellationToken);
        if (orderNumber is null)
            return orders.Take(MaxCardOrders).ToList();

        if (orders.FirstOrDefault(o => string.Equals(o.OrderNumber.Trim(), orderNumber, StringComparison.OrdinalIgnoreCase)) is { } own)
            return [own];

        try
        {
            var order = await orderReader.ReadAsync(widget.CompanyId, extension.Id, orderNumber, cancellationToken);
            return StorefrontContactRules.TryNormalizeMobile(order.DeliveryAddress?.Phone) == phone ? [order] : [];
        }
        catch (AppException ex) when (ex.ErrorCode == AppErrors.OrderTrackingOrderNotFound.ErrorCode)
        {
            return [];
        }
    }

    private async Task<IReadOnlyList<OrderTrackingProviderOrder>> ReadMemberOrdersAsync(
        StorefrontWidget widget, Guid extensionId, string phone, CancellationToken cancellationToken)
    {
        var gateway = await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken);
        if (gateway is null || await gateway.FindMemberByPhoneAsync(widget.CompanyId, phone, cancellationToken) is not { } member)
            return [];

        return await orderReader.ReadByCustomerAsync(widget.CompanyId, extensionId, member.ExternalId, MaxReadOrders, cancellationToken);
    }

    /// <summary>Telefonla üye aranamayan platformda (ikas) sipariş yalnız numarasıyla bulunur.</summary>
    private async Task<bool> IsOrderNumberRequiredAsync(StorefrontWidget widget, CancellationToken cancellationToken)
        => await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is null;

    private async Task<StorefrontOrderLookupCard> LookupCardAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, CancellationToken cancellationToken)
    {
        var phone = SessionPhone(session);
        return new StorefrontOrderLookupCard(
            phone is null ? null : StorefrontContactRules.MaskMobile(phone),
            phone is not null && phoneVerification.IsVerified(session, phone),
            orderNumber,
            await IsOrderNumberRequiredAsync(widget, cancellationToken));
    }

    private StorefrontOrderCodeCard CodeCard(StorefrontChatSession session, string? orderNumber)
    {
        var pending = phoneVerification.GetPendingCard(session);
        return new StorefrontOrderCodeCard(pending.MaskedPhone, pending.ExpireSeconds, pending.CanResend, orderNumber);
    }

    private static StorefrontActionResult ToResult(StorefrontOrderStatusLookup lookup) => new(
        lookup.Status switch
        {
            Statuses.Found when lookup.Card is StorefrontOrderStatusCard { Orders.Count: > 1 } => "Son siparişlerinizin durumu:",
            Statuses.Found => "Siparişinizin durumu:",
            Statuses.NeedsOrderNumber => "Siparişinizi bulabilmem için sipariş numaranızı yazın.",
            Statuses.NotFound => "Bu telefon numarasına ait bir sipariş bulamadım. Siparişi başka bir numarayla verdiyseniz o numarayı, biliyorsanız sipariş numaranızı da yazıp tekrar deneyin.",
            _ => "Sipariş bilgilerinize şu anda ulaşamıyorum. Biraz sonra tekrar deneyin.",
        },
        lookup.Card);

    /// <summary>Kişisel bilgi (ad, adres, telefon) karta girmez.</summary>
    private static StorefrontOrderStatusItem ToItem(OrderTrackingProviderOrder order, StorefrontWidget widget) => new(
        order.OrderNumber,
        OrderDay(order.OrderDate),
        StateCode(order.State),
        order.StatusName ?? DefaultStatusName(order.State),
        order.CargoCompanyName,
        order.CargoTrackingNumber,
        order.CargoTrackingLink,
        order.Items.Take(MaxCardLines).Select(i => new StorefrontOrderStatusLine(
            i.ProductName ?? "Ürün",
            i.Options.Count == 0 ? null : string.Join(" / ", i.Options),
            i.Quantity,
            StorefrontDomainRules.ResolveSiteUrl(i.ImageUrl, widget.AllowedDomains))).ToList(),
        order.Items.Count);

    /// <summary>Ticimax Türkiye saatini, ikas UTC'yi verir.</summary>
    private static DateOnly? OrderDay(DateTime? date) => date is not { } value
        ? null
        : DateOnly.FromDateTime(value.Kind == DateTimeKind.Utc ? StorefrontWorkingHours.ToTurkeyTime(value) : value);

    private static string StateCode(OrderTrackingOrderState state) => state switch
    {
        OrderTrackingOrderState.Received => StorefrontCodes.OrderStates.Received,
        OrderTrackingOrderState.Delivered => StorefrontCodes.OrderStates.Delivered,
        OrderTrackingOrderState.Cancelled => StorefrontCodes.OrderStates.Cancelled,
        OrderTrackingOrderState.Refunded => StorefrontCodes.OrderStates.Refunded,
        _ => StorefrontCodes.OrderStates.InProgress,
    };

    private static string DefaultStatusName(OrderTrackingOrderState state) => state switch
    {
        OrderTrackingOrderState.Received => "Sipariş alındı",
        OrderTrackingOrderState.Delivered => "Teslim edildi",
        OrderTrackingOrderState.Cancelled => "İptal edildi",
        OrderTrackingOrderState.Refunded => "İade edildi",
        _ => "Hazırlanıyor",
    };

    private static string RequestedPhone(StorefrontChatSession session, string? phone)
        => string.IsNullOrWhiteSpace(phone)
            ? SessionPhone(session) ?? throw StorefrontErrors.PhoneInvalid
            : StorefrontContactRules.NormalizeMobile(phone);

    private static string? SessionPhone(StorefrontChatSession session)
        => StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone) ?? StorefrontContactRules.TryNormalizeMobile(session.VisitorPhone);

    /// <summary>"#1024 " → "1024"; boşsa null.</summary>
    private static string? CleanOrderNumber(string? value)
        => value?.Trim().TrimStart('#').Trim() is { Length: > 0 } number ? number : null;
}
