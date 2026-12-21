using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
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
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.OrderLookupStatuses;
using VerifyRules = Storefront.Persistance.Concretes.Services.OrderStatus.StorefrontOrderVerifyRules;
using CompanySettingKeys = Domain.Entities.CompanySettingKeys;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <inheritdoc />
public class StorefrontOrderStatusService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontPhoneVerificationService phoneVerification,
    IOrderTrackingOrderReader orderReader,
    IStorefrontOrderCancelService cancelService,
    IStorefrontReturnService returnService,
    StorefrontOrderGatewayResolver gatewayResolver,
    StorefrontShownOrderReader shownOrders,
    StorefrontCargoTrackReader cargoTracks,
    ICompanySettingService companySettings,
    IStorefrontShortcutService shortcutService,
    IStorefrontOperatorRequestService operatorRequestService,
    IMemoryCache cache,
    ILogger<StorefrontOrderStatusService> logger) : IStorefrontOrderStatusService
{
    /// <summary>Sohbette siparişi bulunamayanın hakkı; dolunca yeniden aranmaz, ziyaretçi yönlendirilir.</summary>
    public const int MaxLookupFailures = 3;
    private const string LookupFailedReason = "Ziyaretçi siparişini sohbette bulamadı.";
    /// <summary>Üyenin siparişlerinden okunan en fazla kayıt; yazılan sipariş numarası önce bunlarda aranır.</summary>
    private const int MaxReadOrders = 10;
    private const int MaxCardOrders = 3;
    private const int MaxCardLines = 5;
    private const int MaxOrderNumberLength = 50;
    /// <summary>Aynı numaraya / aynı adresten farklı sohbetler açılarak bir saatte istenebilecek en fazla kod.</summary>
    private const int MaxCodesPerPhone = 5;
    private const int MaxCodesPerIp = 20;
    private static readonly TimeSpan CodeLimitWindow = TimeSpan.FromHours(1);
    /// <summary>
    /// Sipariş numarası + telefonla yanlış deneme: aynı siparişe (sohbetten bağımsız) ve aynı adresten. Sohbet başına sınır
    /// <see cref="MaxLookupFailures"/>'tır; bu sınırlar yeni sohbet açılarak numara denenmesin diyedir.
    /// </summary>
    private const int MaxPhoneAttemptsPerOrder = 5;
    private const int MaxPhoneAttemptsPerIp = 20;
    private static readonly TimeSpan PhoneAttemptOrderWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan PhoneAttemptIpWindow = TimeSpan.FromHours(1);
    /// <summary>Sipariş numarası + telefonla açılan siparişte iptal / iade bu süre içinde yapılır (SMS doğrulamasıyla aynı).</summary>
    private static readonly TimeSpan RecentOrderMatch = TimeSpan.FromMinutes(30);
    private const string PhoneNotFoundText =
        "Bu sipariş numarası ve telefon numarasıyla eşleşen bir sipariş bulamadım. Numaraları kontrol edip tekrar deneyin; siparişi verirken yazdığınız cep telefonunu girmelisiniz.";

    private static readonly HashSet<string> Actions = new(StringComparer.Ordinal)
    {
        StorefrontCodes.ChatActions.RequestOrderCode,
        StorefrontCodes.ChatActions.ResendOrderCode,
        StorefrontCodes.ChatActions.VerifyOrderCode,
        StorefrontCodes.ChatActions.VerifyOrderPhone,
        StorefrontCodes.ChatActions.CancelOrder,
        StorefrontCodes.ChatActions.StartReturn,
        StorefrontCodes.ChatActions.CreateReturn,
    };

    /// <inheritdoc />
    public bool IsEnabled(StorefrontWidget widget)
        => widget.IsOrderStatusEnabled && (VerifyRules.AllowsSms(widget) || VerifyRules.AllowsPhone(widget));

    /// <inheritdoc />
    public bool CanHandle(string action) => Actions.Contains(action);

    /// <inheritdoc />
    public async Task<StorefrontOrderStatusLookup> LookupAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, StorefrontOrderIntent intent, CancellationToken cancellationToken = default)
    {
        if (await RedirectAsync(widget, session, cancellationToken) is { } redirect)
            return redirect;

        // Numarayı model yazar; okunamayan numara aramayı durdurmaz, ziyaretçi kartta düzeltir.
        var number = CleanOrderNumber(orderNumber) is { Length: <= MaxOrderNumberLength } cleaned ? cleaned : null;

        if (StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone) is { } phone)
        {
            if (number is null && await IsOrderNumberRequiredAsync(widget, cancellationToken)
                && (await shownOrders.GetOrderNumbersAsync(session.Id, cancellationToken)).Count == 0)
                return new StorefrontOrderStatusLookup(Statuses.NeedsOrderNumber, await LookupCardAsync(widget, session, null, intent, cancellationToken));

            return await ReadAsync(widget, session, phone, number, intent, isPhoneProven: true, cancellationToken);
        }

        // Sipariş numarası + telefonla açılan numara: yalnız numarası yazılan ya da sohbette gösterilen siparişlere bakılır.
        if (MatchedPhone(widget, session) is { } matched
            && (number is not null || (await shownOrders.GetOrderNumbersAsync(session.Id, cancellationToken)).Count > 0))
            return await ReadAsync(widget, session, matched, number, intent, isPhoneProven: false, cancellationToken);

        StorefrontChatCard card = VerifyRules.AllowsSms(widget) && session.PhoneCodePhone is { } pending && phoneVerification.HasPendingCode(session, pending)
            ? CodeCard(session, number, intent)
            : await LookupCardAsync(widget, session, number, intent, cancellationToken);
        return new StorefrontOrderStatusLookup(Statuses.NeedsVerification, card);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontReturnLineVariants>> GetReturnVariantsAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, IReadOnlyCollection<string> lineIds, CancellationToken cancellationToken = default)
    {
        if (!returnService.IsEnabled(widget)
            || CleanOrderNumber(orderNumber) is not { Length: <= MaxOrderNumberLength } number
            || ProvenPhone(widget, session) is not { } proof
            || await FindOwnOrderAsync(widget, session, proof.Phone, number, proof.IsSmsVerified, StorefrontErrors.OrderReturnFailed, cancellationToken) is not { } order)
            throw StorefrontErrors.OrderReturnUnavailable;

        return await returnService.GetVariantsAsync(widget, order.OrderNumber.Trim(), lineIds, cancellationToken);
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

        switch (action)
        {
            case StorefrontCodes.ChatActions.CancelOrder:
                return await CancelAsync(widget, session, RequireOrderNumber(orderNumber), client, cancellationToken);
            case StorefrontCodes.ChatActions.StartReturn:
                return await StartReturnAsync(widget, session, RequireOrderNumber(orderNumber), client, cancellationToken);
            case StorefrontCodes.ChatActions.CreateReturn:
                return await CreateReturnAsync(widget, session, RequireOrderNumber(orderNumber), request.Return, client, cancellationToken);
        }

        var intent = request.Intent;
        // Hakkı dolan ziyaretçiye kod gönderilmez, sipariş aranmaz.
        if (await RedirectAsync(widget, session, cancellationToken) is { } redirect)
            return ToResult(redirect, intent, widget);

        if (action == StorefrontCodes.ChatActions.VerifyOrderPhone)
            return await VerifyPhoneAsync(widget, session, orderNumber, request.Phone, intent, client, cancellationToken);

        if (action == StorefrontCodes.ChatActions.VerifyOrderCode)
        {
            EnsureSmsAllowed(widget);
            await phoneVerification.VerifyAsync(session, request.Code, cancellationToken);
            // Sipariş okunamasa da doğrulama kaybolmaz; kod ikinci kez kullanılamaz.
            await sessionRepository.SaveChangesAsync();
            return ToResult(await LookupAsync(widget, session, orderNumber, intent, cancellationToken), intent, widget);
        }

        // Numarasız arama yapılamayan platformda boş yere SMS gönderilmez.
        if (orderNumber is null && await IsOrderNumberRequiredAsync(widget, cancellationToken))
            throw StorefrontErrors.FieldRequired("Sipariş numarası");

        var isResend = action == StorefrontCodes.ChatActions.ResendOrderCode;
        var phone = isResend
            ? session.PhoneCodePhone ?? throw StorefrontErrors.VerificationCodeExpired
            : RequestedPhone(session, request.Phone);

        // Bekleyen kod varsa numara iptal için yeniden doğrulanıyordur; "tekrar gönder" yeni kod gönderir.
        if (!isResend && phoneVerification.IsVerified(session, phone))
            return ToResult(await ReadAsync(widget, session, phone, orderNumber, intent, isPhoneProven: true, cancellationToken), intent, widget);

        EnsureSmsAllowed(widget);

        if (isResend || !phoneVerification.HasPendingCode(session, phone))
            await SendCodeAsync(widget, session, phone, client, cancellationToken);

        return new StorefrontActionResult("Telefonunuza gönderilen 6 haneli kodu girin.", CodeCard(session, orderNumber, intent));
    }

    /// <summary>Karttaki "Siparişi iptal et".</summary>
    private async Task<StorefrontActionResult> CancelAsync(
        StorefrontWidget widget, StorefrontChatSession session, string orderNumber, StorefrontClientContext client, CancellationToken cancellationToken)
    {
        if (await cancelService.GetPolicyAsync(widget, cancellationToken) is null)
            throw StorefrontErrors.OrderCancelUnavailable;

        var (own, answer) = await ResolveOwnOrderAsync(
            widget, session, orderNumber, StorefrontOrderIntent.Cancel, StorefrontErrors.OrderCancelFailed, client, cancellationToken);
        if (own is null)
            return answer!;

        var order = own.Order;
        var outcome = await cancelService.CancelAsync(
            widget,
            session,
            ToCancelRequest(order, own.Phone),
            cancellationToken);
        return new StorefrontActionResult(outcome.Text, new StorefrontOrderStatusCard([ToItem(order, widget, outcome.Stage, cancelMode: null, canReturn: false)]));
    }

    /// <summary>Karttaki "İade / değişim talebi": talep açılabiliyorsa form, açılamıyorsa nedeni.</summary>
    private async Task<StorefrontActionResult> StartReturnAsync(
        StorefrontWidget widget, StorefrontChatSession session, string orderNumber, StorefrontClientContext client, CancellationToken cancellationToken)
    {
        var (own, answer) = await ResolveReturnOrderAsync(widget, session, orderNumber, client, cancellationToken);
        if (own is null)
            return answer!;

        var form = await returnService.GetFormAsync(widget, own.Order.OrderNumber.Trim(), cancellationToken);
        return ToResult(ToReturnLookup(form, own.Order, widget), StorefrontOrderIntent.Return, widget);
    }

    /// <summary>İade / değişim formu gönderildi. Sipariş, adet ve kurallar talep açılırken siteden yeniden denetlenir.</summary>
    private async Task<StorefrontActionResult> CreateReturnAsync(
        StorefrontWidget widget, StorefrontChatSession session, string orderNumber, StorefrontReturnInput? input,
        StorefrontClientContext client, CancellationToken cancellationToken)
    {
        if (input is null)
            throw StorefrontErrors.OrderReturnLinesRequired;

        var (own, answer) = await ResolveReturnOrderAsync(widget, session, orderNumber, client, cancellationToken);
        if (own is null)
            return answer!;

        return await returnService.CreateAsync(
            widget,
            session,
            new StorefrontReturnRequest(
                own.Order.OrderNumber.Trim(),
                own.Order.Items.Select(i => new StorefrontReturnProduct(i.LineId, i.ProductName ?? "Ürün", OptionText(i))).ToList(),
                input,
                client.Ip),
            cancellationToken);
    }

    private Task<(OwnOrder? Own, StorefrontActionResult? Answer)> ResolveReturnOrderAsync(
        StorefrontWidget widget, StorefrontChatSession session, string orderNumber, StorefrontClientContext client, CancellationToken cancellationToken)
        => returnService.IsEnabled(widget)
            ? ResolveOwnOrderAsync(widget, session, orderNumber, StorefrontOrderIntent.Return, StorefrontErrors.OrderReturnFailed, client, cancellationToken)
            : throw StorefrontErrors.OrderReturnUnavailable;

    /// <summary>
    /// Siparişte değişiklik yapan işlemden önce numara yeniden denetlenir: telefon yakın zamanda doğrulanmış ve sipariş o numaranın
    /// olmalıdır. Doğrulama eskidiyse yeni kod gönderilir, kod girilince ziyaretçi işleme kaldığı yerden döner. Sipariş dönmezse
    /// ziyaretçiye gösterilecek cevap döner.
    /// </summary>
    private async Task<(OwnOrder? Own, StorefrontActionResult? Answer)> ResolveOwnOrderAsync(
        StorefrontWidget widget, StorefrontChatSession session, string orderNumber, StorefrontOrderIntent intent, AppException failure,
        StorefrontClientContext client, CancellationToken cancellationToken)
    {
        var verified = StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone);
        if (verified is null && MatchedPhone(widget, session) is null)
            return (null, ToResult(await LookupAsync(widget, session, orderNumber, intent, cancellationToken), intent, widget));

        var isSmsVerified = verified is not null && phoneVerification.IsRecentlyVerified(session, verified);
        var phone = isSmsVerified ? verified : RecentlyMatchedPhone(widget, session);
        if (phone is null)
        {
            if (verified is not null && VerifyRules.AllowsSms(widget))
            {
                if (!phoneVerification.HasPendingCode(session, verified))
                    await SendCodeAsync(widget, session, verified, client, cancellationToken);
                var purpose = intent == StorefrontOrderIntent.Return
                    ? $"{StorefrontReturnKinds.Title(widget)} talebi oluşturabilmek"
                    : "Siparişinizi iptal edebilmek";
                return (null, new StorefrontActionResult($"{purpose} için telefonunuza gönderilen 6 haneli kodu girin.", CodeCard(session, orderNumber, intent)));
            }

            // Numara telefonla açılmıştı ve süresi geçti (ya da SMS yolu kapalı): ziyaretçi sipariş numarası + telefonu yeniden yazar.
            var again = await LookupCardAsync(widget, session, orderNumber, intent, cancellationToken) with { IsVerified = false, IsPhoneFirst = true };
            return (null, ToResult(new StorefrontOrderStatusLookup(Statuses.NeedsVerification, again), intent, widget));
        }

        if (await FindOwnOrderAsync(widget, session, phone, orderNumber, isSmsVerified, failure, cancellationToken) is { } order)
            return (new OwnOrder(order, phone), null);

        var notFound = new StorefrontOrderStatusLookup(Statuses.NotFound, await LookupCardAsync(widget, session, orderNumber, intent, cancellationToken));
        return (null, ToResult(notFound, intent, widget));
    }

    private static StorefrontOrderCancelRequest ToCancelRequest(OrderTrackingProviderOrder order, string phone) => new(
        order.OrderNumber.Trim(),
        phone,
        order.DeliveryAddress?.RecipientName ?? order.CustomerName,
        order.Payment?.Name,
        OrderDay(order.OrderDate),
        Math.Round((decimal)order.TotalAmount, 2, MidpointRounding.AwayFromZero),
        (int)Math.Round(order.Items.Sum(i => i.Quantity), MidpointRounding.AwayFromZero),
        string.Join(", ", order.Items.Select(i =>
            $"{i.ProductName ?? "Ürün"}{(i.Options.Count == 0 ? null : $" ({string.Join(" / ", i.Options)})")} x{i.Quantity:0.##}")));

    /// <summary>Doğrulanan numaranın bu numaralı siparişi; yoksa null. Site okunamazsa ziyaretçi yeniden deneyebilir.</summary>
    private async Task<OrderTrackingProviderOrder?> FindOwnOrderAsync(
        StorefrontWidget widget, StorefrontChatSession session, string phone, string orderNumber, bool isPhoneProven, AppException failure,
        CancellationToken cancellationToken)
    {
        try
        {
            return (await FindOrdersAsync(widget, session, phone, orderNumber, isPhoneProven, cancellationToken)).FirstOrDefault();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "İptal / iade edilecek sipariş okunamadı. Session={SessionId}", session.Id);
            throw failure;
        }
    }

    /// <summary>
    /// SMS kodu yerine sipariş numarası + siparişteki telefon: yazılan numara siparişin teslimat telefonuyla uyuşursa o sipariş
    /// gösterilir ve numara bu sohbette hatırlanır (<see cref="StorefrontChatSession.OrderMatchPhone"/>). Numara SMS ile doğrulanmış
    /// sayılmaz: sonraki sorularda da yalnız numarası yazılan ya da gösterilen siparişlere bakılır. Bulunamayan deneme sohbetin hakkından
    /// düşer; aynı siparişe ve aynı adresten yapılan yanlış denemeler de sınırlıdır.
    /// </summary>
    private async Task<StorefrontActionResult> VerifyPhoneAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, string? phoneText, StorefrontOrderIntent intent,
        StorefrontClientContext client, CancellationToken cancellationToken)
    {
        if (!VerifyRules.AllowsPhone(widget))
            throw StorefrontErrors.OrderVerifyMethodDisabled;

        var number = RequireOrderNumber(orderNumber);
        var phone = StorefrontContactRules.NormalizeMobile(phoneText ?? string.Empty);
        var orderKey = $"storefront-order-phone:{widget.CompanyId:N}:{number.ToUpperInvariant()}";
        var ipKey = string.IsNullOrEmpty(client.Ip) ? null : $"storefront-order-phone-ip:{widget.CompanyId:N}:{client.Ip}";
        if (FailedAttempts(orderKey) >= MaxPhoneAttemptsPerOrder || (ipKey is not null && FailedAttempts(ipKey) >= MaxPhoneAttemptsPerIp))
            throw StorefrontErrors.OrderPhoneAttemptsExceeded;

        OrderTrackingProviderOrder? order;
        try
        {
            var extension = await referenceRepository.GetEnabledExtensionAsync(widget.CompanyExtensionId, cancellationToken)
                ?? throw StorefrontErrors.OrderStatusUnavailable;
            order = await ReadByNumberAsync(widget.CompanyId, extension.Id, number, phone, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbette sipariş numarası + telefonla sipariş okunamadı. Session={SessionId}", session.Id);
            var unavailable = await LookupCardAsync(widget, session, number, intent, cancellationToken) with { IsPhoneFirst = true };
            return ToResult(new StorefrontOrderStatusLookup(Statuses.Unavailable, unavailable), intent, widget);
        }

        if (order is null)
        {
            CountFailure(orderKey, PhoneAttemptOrderWindow);
            if (ipKey is not null)
                CountFailure(ipKey, PhoneAttemptIpWindow);
            var failed = await NotFoundAsync(widget, session, number, intent, cancellationToken, isPhoneFirst: true);
            return failed.Status == Statuses.NotFound
                ? new StorefrontActionResult(PhoneNotFoundText, failed.Card)
                : ToResult(failed, intent, widget);
        }

        cache.Remove(orderKey);
        session.OrderMatchPhone = phone;
        session.OrderMatchDate = DateTime.UtcNow;
        await sessionRepository.SaveChangesAsync();
        return ToResult(await ReadAsync(widget, session, phone, number, intent, isPhoneProven: false, cancellationToken, [order]), intent, widget);
    }

    private int FailedAttempts(string key) => cache.TryGetValue(key, out int count) ? count : 0;

    private void CountFailure(string key, TimeSpan window) => cache.Set(key, FailedAttempts(key) + 1, window);

    /// <summary>Sipariş numarası + telefonla uyuşan numara; telefon yolu kapandıysa yok sayılır.</summary>
    private static string? MatchedPhone(StorefrontWidget widget, StorefrontChatSession session)
        => VerifyRules.AllowsPhone(widget) ? StorefrontContactRules.TryNormalizeMobile(session.OrderMatchPhone) : null;

    /// <summary>İptal / iade için yakın zamanda uyuşmuş numara (<see cref="RecentOrderMatch"/>).</summary>
    private static string? RecentlyMatchedPhone(StorefrontWidget widget, StorefrontChatSession session)
        => session.OrderMatchDate >= DateTime.UtcNow - RecentOrderMatch ? MatchedPhone(widget, session) : null;

    /// <summary>Siparişe bakılacak numara: SMS ile doğrulanan, yoksa sipariş numarası + telefonla uyuşan.</summary>
    private static (string Phone, bool IsSmsVerified)? ProvenPhone(StorefrontWidget widget, StorefrontChatSession session)
        => StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone) is { } verified
            ? (verified, true)
            : MatchedPhone(widget, session) is { } matched ? (matched, false) : null;

    /// <summary>Mağaza SMS yolunu kapattıysa (ya da terminal seçilmediyse) kod gönderilmez, girilen kod kabul edilmez.</summary>
    private static void EnsureSmsAllowed(StorefrontWidget widget)
    {
        if (!VerifyRules.AllowsSms(widget))
            throw StorefrontErrors.OrderVerifyMethodDisabled;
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
    /// isPhoneProven: numara SMS koduyla doğrulandı (üyenin siparişlerine de bakılır); değilse yalnız sipariş numarası + telefonla
    /// uyuştu. knownOrders: sipariş az önce okunduysa yeniden okunmaz.
    /// </summary>
    private async Task<StorefrontOrderStatusLookup> ReadAsync(
        StorefrontWidget widget, StorefrontChatSession session, string phone, string? orderNumber, StorefrontOrderIntent intent,
        bool isPhoneProven, CancellationToken cancellationToken, IReadOnlyList<OrderTrackingProviderOrder>? knownOrders = null)
    {
        try
        {
            var orders = knownOrders ?? await FindOrdersAsync(widget, session, phone, orderNumber, isPhoneProven, cancellationToken);
            if (orders.Count == 0)
                return await NotFoundAsync(widget, session, orderNumber, intent, cancellationToken);

            // Tek siparişte ziyaretçi bir kez daha düğmeye basmaz; hangisi olduğu belli değilse siparişini karttan seçer.
            if (intent == StorefrontOrderIntent.Return && orders.Count == 1 && returnService.IsEnabled(widget)
                && (phoneVerification.IsRecentlyVerified(session, phone) || RecentlyMatchedPhone(widget, session) == phone)
                && await TryGetReturnFormAsync(widget, session, orders[0], cancellationToken) is { } form)
                return ToReturnLookup(form, orders[0], widget);

            var policy = await cancelService.GetPolicyAsync(widget, cancellationToken, orders.Select(o => o.OrderNumber).ToList());
            var returnRequiresDelivery = returnService.IsEnabled(widget) && (await companySettings.GetValuesAsync(widget.CompanyId))
                .GetBool(CompanySettingKeys.ReturnClaimRequiresDelivery, false);
            var tracks = await cargoTracks.ReadAsync(widget, orders, cancellationToken);
            return new StorefrontOrderStatusLookup(
                Statuses.Found, new StorefrontOrderStatusCard(orders
                    .Select(o => ToItem(o, widget, policy, returnRequiresDelivery) with { CargoTrack = tracks.GetValueOrDefault(o.OrderNumber) })
                    .ToList()));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbette sipariş durumu okunamadı. Session={SessionId}", session.Id);
            return new StorefrontOrderStatusLookup(Statuses.Unavailable, await LookupCardAsync(widget, session, orderNumber, intent, cancellationToken));
        }
    }

    /// <summary>Bulunamayan her arama hakkından düşer; son hakta ziyaretçi yeniden denemek yerine yönlendirilir.</summary>
    private async Task<StorefrontOrderStatusLookup> NotFoundAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, StorefrontOrderIntent intent, CancellationToken cancellationToken,
        bool isPhoneFirst = false)
    {
        session.OrderLookupFailCount++;
        await sessionRepository.SaveChangesAsync();

        return await RedirectAsync(widget, session, cancellationToken)
            ?? new StorefrontOrderStatusLookup(
                Statuses.NotFound, await LookupCardAsync(widget, session, orderNumber, intent, cancellationToken) with { IsPhoneFirst = isPhoneFirst });
    }

    /// <summary>
    /// Sipariş <see cref="MaxLookupFailures"/> kez bulunamadıysa bu sohbette yeniden aranmaz: ziyaretçi Sipariş Takip sayfasına,
    /// sayfa yoksa yetkiliye yönlendirilir. Hak dolmadıysa ya da yönlendirilecek yer yoksa null; ziyaretçi denemeyi sürdürür.
    /// </summary>
    private async Task<StorefrontOrderStatusLookup?> RedirectAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken)
    {
        if (session.OrderLookupFailCount < MaxLookupFailures)
            return null;

        if (await GetOrderTrackingLinkAsync(widget, cancellationToken) is { } link)
            return new StorefrontOrderStatusLookup(Statuses.AttemptsExceeded, link);

        if (!operatorRequestService.IsEnabled(widget))
            return null;

        // Yetkiliye zaten bildirildiyse yeniden sorulmaz.
        var card = operatorRequestService.Offer(widget, session, LookupFailedReason)
            ?? new StorefrontOperatorRequestCard(session.OperatorRequestReason, IsSent: true);
        return new StorefrontOrderStatusLookup(Statuses.AttemptsExceeded, card);
    }

    /// <summary>Sipariş Takip sayfasının düğmesi (yönlendirmelerdeki adıyla); sayfa yoksa ya da okunamazsa null.</summary>
    private async Task<StorefrontLinkCard?> GetOrderTrackingLinkAsync(StorefrontWidget widget, CancellationToken cancellationToken)
    {
        try
        {
            var links = await shortcutService.GetAssistantLinksAsync(widget, cancellationToken);
            return links.FirstOrDefault(l => l.Type == StorefrontCodes.ShortcutTypes.OrderTracking && l.Url is not null) is { } link
                ? new StorefrontLinkCard(link.Label, link.Url!, link.IsPopup)
                : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sipariş Takip sayfası okunamadı. Widget={WidgetId}", widget.Id);
            return null;
        }
    }

    /// <summary>Form okunamazsa null: ziyaretçi siparişini yine görür ve karttaki düğmeyle yeniden deneyebilir.</summary>
    private async Task<StorefrontReturnForm?> TryGetReturnFormAsync(
        StorefrontWidget widget, StorefrontChatSession session, OrderTrackingProviderOrder order, CancellationToken cancellationToken)
    {
        try
        {
            return await returnService.GetFormAsync(widget, order.OrderNumber.Trim(), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbette iade formu okunamadı. Session={SessionId}", session.Id);
            return null;
        }
    }

    /// <summary>Talep açılamayan sipariş, nedeniyle birlikte ve iade düğmesi olmadan gösterilir.</summary>
    private static StorefrontOrderStatusLookup ToReturnLookup(StorefrontReturnForm form, OrderTrackingProviderOrder order, StorefrontWidget widget)
        => form.Card is { } card
            ? new StorefrontOrderStatusLookup(Statuses.ReturnForm, card)
            : new StorefrontOrderStatusLookup(
                Statuses.Found, new StorefrontOrderStatusCard([ToItem(order, widget, stage: null, cancelMode: null, canReturn: false)]), form.BlockReasons);

    /// <summary>
    /// Önce numaranın sitedeki üyesinin siparişlerine bakılır. Yazılan sipariş numarası onlarda yoksa (üye olmadan ya da başka
    /// üyelikle verilmiş sipariş) sipariş numarasıyla okunur ve yalnız teslimat telefonu doğrulanan numaraysa kabul edilir.
    /// Numara yazılmadıysa ve üyenin siparişi yoksa bu sohbette son gösterilen siparişlere aynı kuralla yeniden bakılır.
    /// Numara SMS ile doğrulanmadıysa (isPhoneProven false; sipariş numarası + telefonla uyuştu) üyenin siparişlerine bakılmaz:
    /// numarayı bilen başkası o kişinin bütün siparişlerini göremesin.
    /// </summary>
    private async Task<IReadOnlyList<OrderTrackingProviderOrder>> FindOrdersAsync(
        StorefrontWidget widget, StorefrontChatSession session, string phone, string? orderNumber, bool isPhoneProven, CancellationToken cancellationToken)
    {
        var extension = await referenceRepository.GetEnabledExtensionAsync(widget.CompanyExtensionId, cancellationToken)
            ?? throw StorefrontErrors.OrderStatusUnavailable;

        var orders = isPhoneProven ? await ReadMemberOrdersAsync(widget, extension.Id, phone, cancellationToken) : [];
        if (orderNumber is null && orders.Count > 0)
            return orders.Take(MaxCardOrders).ToList();

        if (orders.FirstOrDefault(o => string.Equals(o.OrderNumber.Trim(), orderNumber, StringComparison.OrdinalIgnoreCase)) is { } own)
            return [own];

        IReadOnlyList<string> numbers = orderNumber is null ? await shownOrders.GetOrderNumbersAsync(session.Id, cancellationToken) : [orderNumber];
        var found = new List<OrderTrackingProviderOrder>();
        foreach (var number in numbers.Take(MaxCardOrders))
        {
            if (await ReadByNumberAsync(widget.CompanyId, extension.Id, number, phone, cancellationToken) is { } order)
                found.Add(order);
        }
        return found;
    }

    /// <summary>Numarasıyla okunan sipariş; yoksa ya da teslimat telefonu doğrulanan numara değilse null.</summary>
    private async Task<OrderTrackingProviderOrder?> ReadByNumberAsync(
        Guid companyId, Guid extensionId, string orderNumber, string phone, CancellationToken cancellationToken)
    {
        try
        {
            var order = await orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);
            return StorefrontContactRules.TryNormalizeMobile(order.DeliveryAddress?.Phone) == phone ? order : null;
        }
        catch (AppException ex) when (ex.ErrorCode == AppErrors.OrderTrackingOrderNotFound.ErrorCode)
        {
            return null;
        }
    }

    private async Task<IReadOnlyList<OrderTrackingProviderOrder>> ReadMemberOrdersAsync(
        StorefrontWidget widget, Guid extensionId, string phone, CancellationToken cancellationToken)
    {
        var gateway = await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken);
        if (gateway is not { CanReadMemberOrders: true } || await gateway.FindMemberByPhoneAsync(widget.CompanyId, phone, cancellationToken) is not { } member)
            return [];

        return await orderReader.ReadByCustomerAsync(widget.CompanyId, extensionId, member.ExternalId, MaxReadOrders, cancellationToken);
    }

    /// <summary>Üyenin siparişleri telefonuyla okunamayan platformda (ikas, Shopify) sipariş yalnız numarasıyla bulunur.</summary>
    private async Task<bool> IsOrderNumberRequiredAsync(StorefrontWidget widget, CancellationToken cancellationToken)
        => await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is not { CanReadMemberOrders: true };

    private async Task<StorefrontOrderLookupCard> LookupCardAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? orderNumber, StorefrontOrderIntent intent, CancellationToken cancellationToken)
    {
        var phone = SessionPhone(session);
        return new StorefrontOrderLookupCard(
            phone is null ? null : StorefrontContactRules.MaskMobile(phone),
            phone is not null && phoneVerification.IsVerified(session, phone),
            orderNumber,
            await IsOrderNumberRequiredAsync(widget, cancellationToken),
            IsCancel: intent == StorefrontOrderIntent.Cancel,
            IsReturn: intent == StorefrontOrderIntent.Return,
            VerifyMethod: VerifyRules.CardMethod(widget));
    }

    private StorefrontOrderCodeCard CodeCard(StorefrontChatSession session, string? orderNumber, StorefrontOrderIntent intent)
    {
        var pending = phoneVerification.GetPendingCard(session);
        return new StorefrontOrderCodeCard(
            pending.MaskedPhone, pending.ExpireSeconds, pending.CanResend, orderNumber,
            IsCancel: intent == StorefrontOrderIntent.Cancel, IsReturn: intent == StorefrontOrderIntent.Return);
    }

    private static StorefrontActionResult ToResult(StorefrontOrderStatusLookup lookup, StorefrontOrderIntent intent, StorefrontWidget widget) => new(
        lookup.Status switch
        {
            Statuses.ReturnForm => $"{StorefrontReturnKinds.Title(widget)} talebiniz için ürünü ve nedenini seçin:",
            Statuses.Found when lookup.ReturnBlockReasons is { Count: > 0 } reasons => string.Join(" ", reasons),
            Statuses.Found when intent == StorefrontOrderIntent.Return && lookup.Card is StorefrontOrderStatusCard card => ReturnText(card, widget),
            Statuses.Found when intent == StorefrontOrderIntent.Cancel && lookup.Card is StorefrontOrderStatusCard card => CancelText(card),
            Statuses.Found when lookup.Card is StorefrontOrderStatusCard { Orders.Count: > 1 } => "Son siparişlerinizin durumu:",
            Statuses.Found => "Siparişinizin durumu:",
            // Sohbet bu arada yenilendiyse yeni oturumda doğrulanmış telefon yoktur.
            Statuses.NeedsVerification when intent == StorefrontOrderIntent.Cancel => "Siparişinizi iptal edebilmek için önce telefonunuzu doğrulayın.",
            Statuses.NeedsVerification when intent == StorefrontOrderIntent.Return
                => $"{StorefrontReturnKinds.Title(widget)} talebi oluşturabilmek için önce telefonunuzu doğrulayın.",
            Statuses.NeedsVerification => "Siparişinizi gösterebilmem için önce telefonunuzu doğrulayın.",
            Statuses.NeedsOrderNumber => "Siparişinizi bulabilmem için sipariş numaranızı yazın.",
            Statuses.NotFound => "Bu telefon numarasına ait bir sipariş bulamadım. Siparişi başka bir numarayla verdiyseniz o numarayı, biliyorsanız sipariş numaranızı da yazıp tekrar deneyin.",
            Statuses.AttemptsExceeded => lookup.Card switch
            {
                StorefrontLinkCard => $"Siparişinizi {MaxLookupFailures} denemede bulamadım. Aşağıdaki sayfadan siparişinizi sorgulayabilirsiniz.",
                StorefrontOperatorRequestCard { IsSent: true } => $"Siparişinizi {MaxLookupFailures} denemede bulamadım. Talebiniz yetkiliye iletildi; cevabı bu sohbete yazacak.",
                _ => $"Siparişinizi {MaxLookupFailures} denemede bulamadım. İsterseniz yetkiliye bildireyim; size bu sohbetten dönsün.",
            },
            _ => "Sipariş bilgilerinize şu anda ulaşamıyorum. Biraz sonra tekrar deneyin.",
        },
        lookup.Card);

    /// <summary>İptal etmek isteyen ziyaretçiye siparişleriyle birlikte yazılan mesaj.</summary>
    private static string CancelText(StorefrontOrderStatusCard card)
    {
        if (card.Orders.Any(o => o.CancelMode is not null))
            return card.Orders.Count > 1
                ? "İptal etmek istediğiniz siparişin altındaki düğmeye basın:"
                : "Siparişiniz aşağıda; iptal etmek için altındaki düğmeye basın:";

        return card.Orders switch
        {
            [{ State: StorefrontCodes.OrderStates.CancelRequested }] => "Siparişiniz için iptal talebi zaten alınmış; mağaza sonuçlandıracak.",
            [{ State: StorefrontCodes.OrderStates.Cancelled }] => "Siparişiniz zaten iptal edilmiş.",
            [_] => "Siparişiniz bu aşamada sohbetten iptal edilemiyor. Yardım için mağazayla iletişime geçebilirsiniz.",
            _ => "Siparişlerinizden sohbetten iptal edilebilecek olan yok. Yardım için mağazayla iletişime geçebilirsiniz.",
        };
    }

    /// <summary>İade / değişim isteyen ziyaretçiye siparişleriyle birlikte yazılan mesaj; mağazanın açtığı türe göre yazılır.</summary>
    private static string ReturnText(StorefrontOrderStatusCard card, StorefrontWidget widget)
    {
        var name = StorefrontReturnKinds.Name(widget);
        return card.Orders switch
        {
            [{ CanReturn: true }] => $"Siparişiniz aşağıda; {name} talebi için altındaki düğmeye basın:",
            _ when card.Orders.Any(o => o.CanReturn) => $"{StorefrontReturnKinds.Title(widget)} istediğiniz siparişin altındaki düğmeye basın:",
            [{ CancelMode: not null }] => $"Siparişiniz henüz gönderilmedi; {name} yerine altındaki düğmeyle iptal edebilirsiniz.",
            [_] => $"Siparişiniz için bu aşamada {name} talebi oluşturulamıyor. Yardım için mağazayla iletişime geçebilirsiniz.",
            _ => $"Siparişlerinizden {name} talebi oluşturulabilecek olan yok. Yardım için mağazayla iletişime geçebilirsiniz.",
        };
    }

    /// <summary>İptal kuralı varsa siparişin aşaması ve iptal düğmesi, iade açıksa iade düğmesi de yazılır.</summary>
    private StorefrontOrderStatusItem ToItem(
        OrderTrackingProviderOrder order, StorefrontWidget widget, StorefrontOrderCancelPolicy? policy, bool returnRequiresDelivery)
    {
        var stage = policy?.StageOf(order.OrderNumber.Trim(), order.ResolvedStatusKey, order.CargoTrackingNumber is not null);
        var cancelMode = stage == StorefrontOrderCancelStage.Cancellable ? policy!.Mode : null;
        var canReturn = cancelMode is null && returnService.IsEnabled(widget) && MayReturn(order, returnRequiresDelivery)
            && stage is not (StorefrontOrderCancelStage.Cancelled or StorefrontOrderCancelStage.CancelRequested);
        return ToItem(order, widget, stage, cancelMode, canReturn);
    }

    /// <summary>
    /// Siparişin durumuna göre talep açılabilir mi; yalnız düğmenin görünmesini belirler. Teslim edilmemiş siparişte düğme
    /// kapıda ödemede ve mağaza teslimat şartı koyduysa (<c>return_claim_requires_delivery</c>) görünmez. Süre, kalan adet ve
    /// mağazanın diğer ayarları düğmeye basılınca Sipariş Takip &amp; İade'nin kuralıyla denetlenir.
    /// </summary>
    private static bool MayReturn(OrderTrackingProviderOrder order, bool requiresDelivery) => order.State switch
    {
        OrderTrackingOrderState.Delivered or OrderTrackingOrderState.ReturnRequested => true,
        OrderTrackingOrderState.InProgress => !requiresDelivery && order.CashOnDelivery is null,
        _ => false,
    };

    /// <summary>Kişisel bilgi (ad, adres, telefon) karta girmez.</summary>
    private static StorefrontOrderStatusItem ToItem(
        OrderTrackingProviderOrder order, StorefrontWidget widget, StorefrontOrderCancelStage? stage, string? cancelMode, bool canReturn) => new(
        order.OrderNumber,
        OrderDay(order.OrderDate),
        StateCode(order.State, stage),
        StatusName(order, stage),
        order.CargoCompanyName,
        order.CargoTrackingNumber,
        order.CargoTrackingLink,
        order.Items.Take(MaxCardLines).Select(i => new StorefrontOrderStatusLine(
            i.ProductName ?? "Ürün",
            OptionText(i),
            i.Quantity,
            StorefrontDomainRules.ResolveSiteUrl(i.ImageUrl, widget.AllowedDomains))).ToList(),
        order.Items.Count,
        cancelMode,
        canReturn,
        canReturn ? StorefrontReturnKinds.RequestLabel(widget) : null);

    private static string? OptionText(OrderTrackingProviderItem item) => item.Options.Count == 0 ? null : string.Join(" / ", item.Options);

    /// <summary>Ticimax Türkiye saatini, ikas UTC'yi verir.</summary>
    private static DateOnly? OrderDay(DateTime? date) => date is not { } value
        ? null
        : DateOnly.FromDateTime(value.Kind == DateTimeKind.Utc ? StorefrontWorkingHours.ToTurkeyTime(value) : value);

    /// <summary>Sipariş okunduktan sonra iptal edildiyse (stage) sitenin eski durum adı yazılmaz.</summary>
    private static string StatusName(OrderTrackingProviderOrder order, StorefrontOrderCancelStage? stage) => stage switch
    {
        StorefrontOrderCancelStage.Cancelled => "İptal edildi",
        StorefrontOrderCancelStage.CancelRequested => "İptal talebi alındı",
        _ => order.StatusName ?? DefaultStatusName(order.State),
    };

    private static string StateCode(OrderTrackingOrderState state, StorefrontOrderCancelStage? stage) => state switch
    {
        _ when stage == StorefrontOrderCancelStage.CancelRequested => StorefrontCodes.OrderStates.CancelRequested,
        _ when stage == StorefrontOrderCancelStage.Cancelled => StorefrontCodes.OrderStates.Cancelled,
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
        OrderTrackingOrderState.ReturnRequested => "İade talebi alındı",
        _ => "Hazırlanıyor",
    };

    private static string RequestedPhone(StorefrontChatSession session, string? phone)
        => string.IsNullOrWhiteSpace(phone)
            ? SessionPhone(session) ?? throw StorefrontErrors.PhoneInvalid
            : StorefrontContactRules.NormalizeMobile(phone);

    private static string? SessionPhone(StorefrontChatSession session)
        => StorefrontContactRules.TryNormalizeMobile(session.VerifiedPhone) ?? StorefrontContactRules.TryNormalizeMobile(session.VisitorPhone);

    private static string RequireOrderNumber(string? orderNumber) => orderNumber ?? throw StorefrontErrors.FieldRequired("Sipariş numarası");

    /// <summary>Doğrulanan numaranın siparişi.</summary>
    private sealed record OwnOrder(OrderTrackingProviderOrder Order, string Phone);

    /// <summary>"#1024 " → "1024"; boşsa null.</summary>
    private static string? CleanOrderNumber(string? value)
        => value?.Trim().TrimStart('#').Trim() is { Length: > 0 } number ? number : null;
}
