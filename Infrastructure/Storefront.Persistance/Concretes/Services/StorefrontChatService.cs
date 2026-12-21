using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Attribution;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Order;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.CartReminder;
using Storefront.Persistance.Concretes.Services.Catalog;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Delivery;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public class StorefrontChatService(
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontAssistantService assistantService,
    IStorefrontChatPhotoService photoService,
    IStorefrontVoiceService voiceService,
    IStorefrontLinkPreviewService linkPreviewService,
    IStorefrontCartService cartService,
    IStorefrontCartResumeService cartResumeService,
    IStorefrontProductPairService productPairService,
    IStorefrontCombinationService combinationService,
    IStorefrontCouponService couponService,
    IStorefrontCheckoutService checkoutService,
    IStorefrontStockAlertService stockAlertService,
    IStorefrontPriceAlertService priceAlertService,
    IStorefrontOrderStatusService orderStatusService,
    IStorefrontOrderCancelService orderCancelService,
    IStorefrontReturnService returnService,
    IStorefrontSizeAdviceService sizeAdviceService,
    IStorefrontTryOnService tryOnService,
    IStorefrontDeliveryEstimateService deliveryEstimateService,
    IStorefrontCombinationViewService combinationViewService,
    IStorefrontPageToolService pageToolService,
    IStorefrontOperatorRequestService operatorRequestService,
    IStorefrontLeadService leadService,
    IStorefrontMemberLookupQueue memberLookupQueue,
    IStorefrontBlockedPhoneService blockedPhoneService,
    IStorefrontFileGuardService fileGuardService,
    IStorefrontChatAttachmentService attachmentService,
    IStorefrontProductService productService,
    IStorefrontGeographyService geographyService,
    IStorefrontShortcutService shortcutService,
    IStorefrontClickService clickService,
    IStorefrontAttributionService attributionService,
    IStorefrontChatNotifier notifier,
    StorefrontAssistantMessageWriter messageWriter,
    IStorefrontTypingTracker typingTracker,
    IStorefrontPushNotifier pushNotifier,
    IAiCreditService aiCreditService,
    StorefrontOrderGatewayResolver gatewayResolver,
    StorefrontProductScope productScope,
    StorefrontFeaturedProducts featuredProducts,
    IStorefrontWidgetThemeService themeService,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontChatService> logger) : IStorefrontChatService
{
    private const int MaxOriginLength = 200;
    private const int MaxIpLength = 45;
    private const int MaxUserAgentLength = 400;
    private const int MaxPageTitleLength = 150;
    /// <summary>Karttan bulunan siparişte asistanın cevabı en fazla bu kadar beklenir; kart daha uzun bekletilmez.</summary>
    private static readonly TimeSpan FoundOrderAnswerTimeout = TimeSpan.FromSeconds(15);
    /// <summary>AI cevap veremiyorken (kredi bitti) ziyaretçiye yazılan bilgi; nedeni söylenmez.</summary>
    private const string WaitingOperatorText = "Mesajınızı aldık. Ekibimiz buradan en kısa sürede cevap verecek.";

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<StorefrontChatConfigResponse> GetConfigAsync(StorefrontChatConfigRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken, allowUntested: true);
        // Test modunda sitenin ziyaretçisine yalnız "gösterme" cevabı döner; mağazanın ayarları ve ürünleri okunmaz
        if (IsHiddenByTestMode(widget, client))
            return new StorefrontChatConfigResponse(widget.Title, null, widget.Position, widget.AccentColor, null, IsVisible: false, IsTestMode: true);

        var (isVisible, changesInSeconds) = StorefrontWorkingHours.GetVisibility(widget, DateTime.UtcNow);
        var shortcuts = await shortcutService.GetButtonsAsync(widget, cancellationToken);
        var canOrder = await CanOrderAsync(widget, cancellationToken);
        var hasProducts = await productScope.HasProductsAsync(widget, cancellationToken);
        var theme = await themeService.GetForWidgetAsync(widget.ThemeCode, cancellationToken);
        var welcomeMessage = !string.IsNullOrWhiteSpace(widget.WelcomeMessage) ? widget.WelcomeMessage
            : hasProducts ? await DefaultWelcomeMessageAsync(widget, shortcuts, canOrder, cancellationToken)
            : StorefrontWelcomeMessage.Build(StorefrontModeProfile.For(widget.AssistantMode), leadService.IsEnabled(widget));
        return new StorefrontChatConfigResponse(
            widget.Title, welcomeMessage, widget.Position, widget.AccentColor,
            widget.IsLauncherTextEnabled ? widget.LauncherText : null, CanSendPhoto(widget),
            isVisible, changesInSeconds, shortcuts, theme.Code,
            widget.PrivacyNoticeUrl, canOrder,
            await CanSendVoiceAsync(widget, cancellationToken), _options.MaxVoiceSeconds,
            widget.LauncherStyle, hasProducts && sizeAdviceService.ShowsPageButton(widget), widget.IsSizeFinderInChat,
            hasProducts && await pageToolService.HasAnyAsync(widget, cancellationToken),
            canOrder && StorefrontAdvertSmsConsent.IsAsked(widget),
            hasProducts ? StorefrontPageTeasers.GetActive(widget) : [],
            widget.LogoUrl, widget.Subtitle, widget.LauncherDelaySeconds, widget.IsRatingEnabled, widget.IsFeedbackEnabled,
            widget.IsTeaserShortcutsEnabled, widget.IsPoweredByEnabled, widget.PoweredByUrl ?? StorefrontCodes.PoweredBy.DefaultUrl,
            widget.IsPrivacyConsentRequired && widget.PrivacyNoticeUrl is not null,
            hasProducts,
            hasProducts && theme.ShowsFeaturedProducts
                ? await featuredProducts.GetAsync(widget, cancellationToken)
                : [],
            IsDeliveryEstimateInChat: StorefrontDeliveryEstimateRules.GetSettings(widget).IsInChat,
            IsTestMode: widget.IsTestMode,
            IsStockAlertInChat: widget.IsStockAlertInChat,
            IsCombineInChat: widget.IsCombineInChat,
            IsTryOnInChat: widget.IsTryOnInChat,
            Theme: new StorefrontChatThemeResponse(theme.Code, theme.Css, theme.SendIcon, theme.HasNewChat, theme.DarkSurface));
    }

    /// <summary>Mağaza fotoğrafla aramayı kapatmadı ve sunucuda resimle arama çalışıyor.</summary>
    private bool CanSendPhoto(StorefrontWidget widget) => widget.IsPhotoEnabled && photoService.IsEnabled;

    /// <summary>Mağaza sesli mesajı kapatmadı ve sunucuda yazıya dökme çalışıyor.</summary>
    private async Task<bool> CanSendVoiceAsync(StorefrontWidget widget, CancellationToken cancellationToken)
        => widget.IsVoiceEnabled && await voiceService.IsTranscriptionEnabledAsync(cancellationToken);

    /// <summary>Mağaza açılış mesajı yazmadıysa giden hazır mesaj: asistanın bu mağazada açık olan özelliklerini sayar.</summary>
    private async Task<string> DefaultWelcomeMessageAsync(
        StorefrontWidget widget, IReadOnlyList<StorefrontShortcutResponse> shortcuts, bool canOrder, CancellationToken cancellationToken)
        => StorefrontWelcomeMessage.Build(new StorefrontWelcomeFeatures(
            CanOrder: canOrder,
            CanSearchByPhoto: CanSendPhoto(widget),
            CanShowOrderStatus: orderStatusService.IsEnabled(widget),
            CanCancelOrder: await orderCancelService.GetPolicyAsync(widget, cancellationToken) is not null,
            CanReturnOrder: returnService.IsEnabled(widget),
            HasOrderTrackingPage: shortcuts.Any(s => s.Type == StorefrontCodes.ShortcutTypes.OrderTracking),
            CanAlertStock: stockAlertService.IsEnabled(widget),
            CanAlertPrice: priceAlertService.IsEnabled(widget),
            IsAlertSmsOnly: StorefrontProductAlertRules.Channel(widget) == StorefrontProductAlertChannels.Sms,
            IsExchangeOnly: widget is { IsOrderReturnEnabled: false, IsOrderExchangeEnabled: true },
            CanTryOn: await tryOnService.IsEnabledAsync(widget, cancellationToken),
            CanAdviseSize: sizeAdviceService.IsEnabled(widget)));

    /// <summary>Sepet ve sipariş düğmeleri, mağaza sohbetten sipariş almıyorsa kabul edilmez.</summary>
    private async Task<bool> CanOrderAsync(StorefrontWidget widget, CancellationToken cancellationToken)
        => await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not null;

    /// <inheritdoc />
    public async Task<StorefrontChatSessionResponse> StartSessionAsync(StartStorefrontChatSessionRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;

        // Tarayıcıda kalan token geçerliyse aynı sohbet sürer; geçersizse sessizce yeni oturum açılır.
        if (!string.IsNullOrWhiteSpace(request.SessionToken))
        {
            var existing = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken);
            if (existing is not null)
            {
                Touch(existing, now);
                await sessionRepository.SaveChangesAsync();
                var history = await GetRecentMessagesAsync(existing.Id, cancellationToken);
                return new StorefrontChatSessionResponse(request.SessionToken.Trim(), existing.ExpireDate, false, history,
                    StorefrontPhoneRequestRules.IsRequiredBeforeChat(widget, existing), ToRating(existing), existing.IsBlocked,
                    IsPhoneAsked(widget, existing, history));
            }
        }

        var (session, token) = await CreateSessionAsync(widget, client, now);
        return new StorefrontChatSessionResponse(token, session.ExpireDate, true, [], StorefrontPhoneRequestRules.IsRequiredBeforeChat(widget, session));
    }

    /// <inheritdoc />
    public async Task<StorefrontChatSessionResponse> ResumeCartAsync(ResumeStorefrontCartRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var reminder = await cartResumeService.FindAsync(widget, request.Code, cancellationToken);
        if (!await CanOrderAsync(widget, cancellationToken))
            throw StorefrontErrors.OrderingNotAvailable;

        var now = DateTime.UtcNow;
        var token = request.SessionToken?.Trim() ?? string.Empty;
        var session = await FindActiveSessionAsync(widget.Id, token, now, cancellationToken);
        var isNew = session is null;
        if (session is null)
            (session, token) = await CreateSessionAsync(widget, client, now);

        EnsureNotBlocked(session);
        if (session.MessageCount >= _options.MaxMessagesPerSession)
            throw StorefrontErrors.SessionMessageLimitReached;

        var result = await cartResumeService.ResumeAsync(widget, session, reminder, cancellationToken);
        session.MessageCount++;
        Touch(session, DateTime.UtcNow);
        await messageWriter.AddAsync(session, result.Text, [result.Card], footer: widget.MessageFooter);

        var history = await GetRecentMessagesAsync(session.Id, cancellationToken);
        return new StorefrontChatSessionResponse(token, session.ExpireDate, isNew, history,
            StorefrontPhoneRequestRules.IsRequiredBeforeChat(widget, session), ToRating(session), session.IsBlocked,
            IsPhoneAsked(widget, session, history));
    }

    /// <summary>Yeni oturum; token yalnız burada açık döner.</summary>
    private async Task<(StorefrontChatSession Session, string Token)> CreateSessionAsync(StorefrontWidget widget, StorefrontClientContext client, DateTime now)
    {
        var token = StorefrontTokens.NewSessionToken();
        var session = new StorefrontChatSession
        {
            Id = Guid.NewGuid(),
            CompanyId = widget.CompanyId,
            WidgetId = widget.Id,
            TokenHash = StorefrontTokens.Hash(token),
            Origin = Truncate(client.Origin, MaxOriginLength),
            CreatedIp = Truncate(client.Ip, MaxIpLength),
            UserAgent = Truncate(client.UserAgent, MaxUserAgentLength),
            CreatedDate = now,
            // Yeni oturumda görülmüş mesaj yoktur; null "bilinmiyor" demektir (bu bilgiden önceki oturumlar).
            VisitorReadDate = now,
        };
        Touch(session, now);

        await sessionRepository.AddAsync(session);
        await sessionRepository.SaveChangesAsync();
        return (session, token);
    }

    /// <inheritdoc />
    public async Task<StorefrontChatPhoneResponse> SetPhoneAsync(SetStorefrontChatPhoneRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var name = StorefrontContactRules.OptionalFullName(request.Name);
        var phone = StorefrontContactRules.NormalizeMobile(request.Phone);
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        // Numara değiştiyse önceki numarayla bulunan üye bırakılır (formla girilen müşteri kalır).
        if (session.IsCustomerRecognized && session.VisitorPhone != phone)
        {
            session.CustomerId = null;
            session.IsCustomerRecognized = false;
        }

        session.VisitorPhone = phone;
        session.VisitorName = name ?? session.VisitorName;
        // İzin numaraya aittir: düzeltilen numaranın izni yeniden sorulur.
        if (session.AdvertSmsPhone != phone)
            StorefrontAdvertSmsConsent.Withdraw(session);
        if (request.AcceptsAdvertSms)
            StorefrontAdvertSmsConsent.Accept(session, phone);
        await ApplyPhoneBlockAsync(session, cancellationToken);
        Touch(session, now);
        await sessionRepository.SaveChangesAsync();
        // Telefonunu bırakan kişi hiç yazmasa da Sohbetler'de listelenir; açık ekran hemen yenilensin.
        await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));

        // Numara sitede kayıtlıysa sohbet o üyeyle sürer. Sitenin araması saniyeler sürdüğü için istek onu beklemez: arama
        // sıraya yazılır (StorefrontMemberLookupWorker), sonucu widget yoklamada öğrenir (history → IsRecognized).
        // Engelli numara sohbeti kullanamayacağı için sitede aranmaz.
        if (!session.IsBlocked && session.CustomerId is null)
            memberLookupQueue.Enqueue(new StorefrontMemberLookup(session.Id, phone, client.Ip));
        return new StorefrontChatPhoneResponse(StorefrontContactRules.FormatMobile(phone), session.IsCustomerRecognized && !session.IsBlocked, session.IsBlocked);
    }

    /// <summary>Engelli numara listesindeki telefonu yazan kişinin yeni sohbeti de engellenir.</summary>
    private async Task ApplyPhoneBlockAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        if (session.IsBlocked)
            return;

        var block = await blockedPhoneService.FindAsync(session.CompanyId, session.VisitorPhone, cancellationToken);
        if (block is null)
            return;

        session.IsBlocked = true;
        session.BlockedByUserId = block.CreatedByUserId;
        session.BlockedDate = block.CreatedDate;
    }

    /// <summary>
    /// Sohbetten önce telefon istenmiyorsa numara ilk kez kart formunda (sipariş bilgileri, haber ver, sipariş durumu)
    /// yazılır; engelli numarayla bu işlemler yapılamaz.
    /// </summary>
    private async Task EnsurePhoneAllowedAsync(Guid companyId, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        if (await blockedPhoneService.FindAsync(companyId, request.Customer?.Phone ?? request.Phone, cancellationToken) is not null)
            throw StorefrontErrors.VisitorNotAllowed;
    }

    private static void EnsureNotBlocked(StorefrontChatSession session)
    {
        if (session.IsBlocked)
            throw StorefrontErrors.VisitorNotAllowed;
    }

    /// <summary>Resim ve PDF dışında dosya gönderen ziyaretçi engellenir (widget'ı atlayıp doğrudan gönderilen dosya da).</summary>
    private async Task EnsureFileAllowedAsync(StorefrontChatSession session, string? file, string? fileName, CancellationToken cancellationToken)
    {
        if (await fileGuardService.BlockIfNotAllowedAsync(session, file, fileName, cancellationToken))
            throw StorefrontErrors.VisitorNotAllowed;
    }

    /// <summary>Kart formuyla gelen fotoğraflar: tahmini görsel ve iade / değişim talebi.</summary>
    private static IEnumerable<string?> GetPhotos(StorefrontChatActionRequest request)
        => (request.Return?.Lines ?? []).SelectMany(l => l.Photos ?? []).Prepend(request.TryOn?.Photo);

    /// <inheritdoc />
    public async Task<StorefrontChatFileResponse> ReportFileAsync(ReportStorefrontChatFileRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        return new StorefrontChatFileResponse(
            session.IsBlocked || await fileGuardService.BlockIfNotAllowedAsync(session, request.Head, request.FileName, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontAddressOptionsResponse> GetAddressOptionsAsync(StorefrontAddressOptionsRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        return new StorefrontAddressOptionsResponse(await geographyService.GetOptionsAsync(request.City, request.District, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontReturnVariantsResponse> GetReturnVariantsAsync(StorefrontReturnVariantsRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;
        EnsureNotBlocked(session);

        return new StorefrontReturnVariantsResponse(
            await orderStatusService.GetReturnVariantsAsync(widget, session, request.OrderNumber, request.LineIds ?? [], cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontPageToolsResponse> GetPageToolsAsync(StorefrontPageToolsRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        return new StorefrontPageToolsResponse(await pageToolService.FindToolsAsync(widget, request.ProductId, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontDeliveryPageResponse> GetDeliveryEstimateAsync(
        StorefrontDeliveryPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        // Form istenirken oturum olmayabilir; mağaza istiyorsa ve ad ya da telefon alınmadıysa pencere önce onları ister.
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.City))
            return new StorefrontDeliveryPageResponse(
                await deliveryEstimateService.FindPageFormAsync(widget, request.ProductId, cancellationToken),
                IsContactMissing: StorefrontDeliveryEstimateRules.IsContactRequired(widget)
                    && (session is null || StorefrontPhoneRequestRules.IsContactMissing(session)));
        if (session is null)
            throw StorefrontErrors.SessionNotFound;

        EnsureNotBlocked(session);
        return new StorefrontDeliveryPageResponse(
            Result: await deliveryEstimateService.EstimatePageAsync(widget, session, request.ProductId, request.City, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontStockAlertPageResponse> GetStockAlertPageAsync(
        StorefrontStockAlertPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        // Seçenekler istenirken oturum olmayabilir; mağaza istiyorsa ve ad ya da telefon alınmadıysa pencere önce onları ister.
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.VariantId))
            return new StorefrontStockAlertPageResponse(
                await stockAlertService.FindPageFormAsync(widget, session, request.ProductId, cancellationToken),
                IsContactMissing: widget.IsStockAlertContactRequired && (session is null || StorefrontPhoneRequestRules.IsContactMissing(session)));
        if (session is null)
            throw StorefrontErrors.SessionNotFound;

        EnsureNotBlocked(session);
        // Numara oturumda yoksa ilk kez pencerede yazılır; engelli numarayla istek alınmaz.
        if (await blockedPhoneService.FindAsync(widget.CompanyId, request.Phone, cancellationToken) is not null)
            throw StorefrontErrors.VisitorNotAllowed;
        return new StorefrontStockAlertPageResponse(Result: await stockAlertService.RegisterPageAsync(
            widget, session, request.ProductId, request.VariantId, request.Phone, request.Email, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontCombinationPageResponse> GetCombinationPageAsync(
        StorefrontCombinationPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        if (!combinationViewService.IsEnabled(widget))
            throw StorefrontErrors.CombinationUnavailable;

        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken);
        if (widget.IsCombineContactRequired && (session is null || StorefrontPhoneRequestRules.IsContactMissing(session)))
            return new StorefrontCombinationPageResponse(IsContactMissing: true);
        if (session is not null)
            EnsureNotBlocked(session);
        return new StorefrontCombinationPageResponse(
            await combinationViewService.FindPageAsync(widget, session?.Id, request.ProductId, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontTryOnPageResponse> GetTryOnPageAsync(
        StorefrontTryOnPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken);
        if (request.JobId is { } jobId)
            return new StorefrontTryOnPageResponse(Image: session is null ? null
                : await tryOnService.FindPageImageAsync(widget, session, jobId, cancellationToken));
        if (request.TryOn is null)
            return new StorefrontTryOnPageResponse(
                await tryOnService.FindPageFormAsync(widget, session, request.ProductId, cancellationToken),
                IsContactMissing: widget.IsTryOnContactRequired && (session is null || StorefrontPhoneRequestRules.IsContactMissing(session)));
        if (session is null)
            throw StorefrontErrors.SessionNotFound;

        EnsureNotBlocked(session);
        // Resim ve PDF dışında dosya gönderen ziyaretçi engellenir (sohbetteki gibi).
        await EnsureFileAllowedAsync(session, request.TryOn.Photo, fileName: null, cancellationToken);
        return new StorefrontTryOnPageResponse(
            Image: await tryOnService.CreatePageAsync(widget, session, request.ProductId, request.TryOn, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontSizeAdviceResponse> GetSizeAdviceAsync(StorefrontSizeAdviceRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        if (!sizeAdviceService.ShowsPageButton(widget))
            return new StorefrontSizeAdviceResponse();

        // Sayfa açılışında oturum gelmez, yalnız ürüne bakılır. Pencere açılınca adın ve telefonun bilinip bilinmediği de döner;
        // mağaza ad ve telefon istemiyorsa (IsSizeFinderContactRequired kapalı) form doğrudan gelir.
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken);
        if (request.Size is null)
            return new StorefrontSizeAdviceResponse(
                await sizeAdviceService.FindPageFormAsync(widget, request.ProductId, cancellationToken),
                IsContactMissing: widget.IsSizeFinderContactRequired
                    && (session is null || StorefrontPhoneRequestRules.IsContactMissing(session)));
        if (session is null)
            throw StorefrontErrors.SessionNotFound;

        EnsureNotBlocked(session);
        return new StorefrontSizeAdviceResponse(
            Result: await sizeAdviceService.AdvisePageAsync(widget, session, request.ProductId, request.Size, cancellationToken));
    }

    private static void EnsurePhone(StorefrontWidget widget, StorefrontChatSession session)
    {
        if (StorefrontPhoneRequestRules.IsRequiredBeforeChat(widget, session))
            throw StorefrontErrors.PhoneRequiredBeforeChat;
    }

    /// <summary>Açılan sohbette telefon, ziyaretçi bir şey yazdıysa istenir: sorusu cevaplanmadan bilgi istenmez.</summary>
    private static bool IsPhoneAsked(StorefrontWidget widget, StorefrontChatSession session, IReadOnlyList<StorefrontChatMessageResponse> history)
        => StorefrontPhoneRequestRules.IsAskedAfterAnswer(widget, session)
            && history.Any(m => m.Role == StorefrontConversationRules.RoleName(StorefrontCodes.MessageRoles.Visitor));

    /// <inheritdoc />
    public async Task<SendStorefrontChatMessageResponse> SendMessageAsync(SendStorefrontChatMessageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var hasVoice = !string.IsNullOrWhiteSpace(request.Voice);
        var text = hasVoice ? string.Empty : request.Text?.Trim() ?? string.Empty;
        var hasPhoto = !hasVoice && !string.IsNullOrWhiteSpace(request.Photo);
        var hasDocument = !hasVoice && !hasPhoto && !string.IsNullOrWhiteSpace(request.Document);
        if (text.Length == 0 && !hasPhoto && !hasVoice && !hasDocument)
            throw StorefrontErrors.MessageRequired;
        if (text.Length > _options.MaxMessageLength)
            throw StorefrontErrors.MessageTooLong(_options.MaxMessageLength);

        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        EnsureNotBlocked(session);
        EnsurePhone(widget, session);
        if (session.MessageCount >= _options.MaxMessagesPerSession)
            throw StorefrontErrors.SessionMessageLimitReached;
        if (hasPhoto)
            await EnsureFileAllowedAsync(session, request.Photo, fileName: null, cancellationToken);
        if (hasDocument)
            await EnsureFileAllowedAsync(session, request.Document, request.DocumentName, cancellationToken);

        var photo = hasPhoto ? await ReadPhotoAsync(widget, session, request.Photo!, cancellationToken) : null;
        var cards = new List<StorefrontChatCard>();
        if (await FindViewedAsync(widget, request, client, cancellationToken) is { } viewed)
            cards.Add(viewed);
        if (photo is not null)
            cards.Add(new StorefrontPhotoCard(photo.Url));
        if (hasDocument)
            cards.Add(await StoreDocumentAsync(widget, session, request, cancellationToken));
        if (hasVoice)
        {
            var (card, transcript) = await ReadVoiceAsync(widget, session, request, cancellationToken);
            cards.Add(card);
            // Asistan, arama ve liste özeti yazıya dökülen metni okur
            text = transcript ?? string.Empty;
            // Yazıya dökme saniyeler sürebilir; mesajın tarihi gerçekten kaydedildiği andır
            now = DateTime.UtcNow;
        }

        var teaser = await AddPageTeaserAsync(widget, session, request.PageTeaser, cancellationToken);
        if (teaser is not null)
            now = DateTime.UtcNow;
        var message = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Visitor,
            Content = text,
            CardsJson = StorefrontAssistantMessageWriter.SerializeCards(cards),
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(message);

        session.MessageCount++;
        Touch(session, now);
        StorefrontConversationRules.ApplyMessage(session, message);

        // Oturum ve mesaj aynı bağlamdadır; tek SaveChanges ikisini birlikte yazar. Ziyaretçi mesajı AI'dan önce
        // kaydedilir: AI hata verse de mesaj kaybolmaz ve asistan geçmişi bu mesajla birlikte okur.
        await messageRepository.SaveChangesAsync();
        await messageWriter.NotifyAsync(session, message);

        // Temsilci sohbeti devraldıysa ya da şirketin AI kredisi bittiyse cevabı temsilci verir
        var isWaitingOperator = session.IsAiPaused || !await aiCreditService.HasCreditAsync(session.CompanyId, AppCodes.StorefrontAssistant, cancellationToken);
        // Ziyaretçi sayfayı hemen kapatsa da bildirim gider; sessize alınan sohbette gitmez
        if (!session.IsMuted)
        {
            await pushNotifier.NotifyMessageReceivedAsync(
                new StorefrontMessagePush(session.CompanyId, session.Id, session.VisitorName,
                    StorefrontConversationRules.Preview(message.Content, message.CardsJson),
                    isWaitingOperator || session.OperatorRequestedDate is not null),
                CancellationToken.None);
        }

        // Temsilcinin cevabını widget yoklayarak alır. Ziyaretçi cevapsız kalmasın diye mesai dışındaysa ne zaman
        // dönüleceği, AI beklenirken cevap gelmeyecekse ekibin yazacağı söylenir.
        if (isWaitingOperator)
        {
            var notice = await AddOutOfHoursNoticeAsync(widget, session)
                ?? (session.IsAiPaused ? null : await AddWaitingOperatorNoticeAsync(session));
            return ToSendResponse(widget, session, teaser, message, notice);
        }

        var reply = await assistantService.ReplyAsync(widget, session, photo, cancellationToken);
        var answer = await messageWriter.AddAsync(session, reply.Text, reply.Cards, footer: widget.MessageFooter);

        return ToSendResponse(widget, session, teaser, message, answer);
    }

    /// <summary>
    /// Ziyaretçinin bastığı sayfa balonunun yazısını asistanın mesajı olarak yazar: "evet" gibi cevabın neye verildiği asistanda ve
    /// panelde görünür. Son cevap zaten o yazıysa tekrarlanmaz; balon artık kapalıysa yazılmaz (null).
    /// </summary>
    private async Task<StorefrontChatMessage?> AddPageTeaserAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? page, CancellationToken cancellationToken)
    {
        if (StorefrontPageTeasers.FindText(widget, page) is not { } text || await GetLastAnswerAsync(session.Id, cancellationToken) == text)
            return null;

        return await messageWriter.AddAsync(session, text, [], updatesSummary: false);
    }

    private static SendStorefrontChatMessageResponse ToSendResponse(
        StorefrontWidget widget, StorefrontChatSession session, params StorefrontChatMessage?[] messages)
        => new(messages.OfType<StorefrontChatMessage>().Select(ToResponse).ToList(),
            IsPhoneAsked: StorefrontPhoneRequestRules.IsAskedAfterAnswer(widget, session));

    /// <inheritdoc />
    public async Task<SendStorefrontChatMessageResponse> ExecuteActionAsync(StorefrontChatActionRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        var action = request.Action?.Trim().ToLowerInvariant() ?? string.Empty;
        EnsureNotBlocked(session);
        // SMS iznini geri almak için telefon istenmez: numara, açılan hatırlatmadan bilinir.
        if (action != StorefrontCodes.ChatActions.StopCartReminders)
            EnsurePhone(widget, session);
        if (session.MessageCount >= _options.MaxMessagesPerSession)
            throw StorefrontErrors.SessionMessageLimitReached;

        await EnsurePhoneAllowedAsync(widget.CompanyId, request, cancellationToken);
        foreach (var photo in GetPhotos(request))
            await EnsureFileAllowedAsync(session, photo, fileName: null, cancellationToken);

        // "Gelince haber ver", beden önerisi, tahmini görsel, teslim tarihi, kombin, yetkiliye bildirme, talep ve sipariş durumu sepet
        // gerektirmez; sipariş alınmayan platformda (ikas) da çalışır.
        var result = action switch
        {
            StorefrontCodes.ChatActions.CreateStockAlert => await stockAlertService.RegisterAsync(widget, session, request, cancellationToken),
            StorefrontCodes.ChatActions.CreatePriceAlert => await priceAlertService.RegisterAsync(widget, session, request, cancellationToken),
            StorefrontCodes.ChatActions.RecommendSize => await sizeAdviceService.HandleAsync(widget, session, request, cancellationToken),
            StorefrontCodes.ChatActions.CreateTryOn => await tryOnService.HandleAsync(widget, session, request, cancellationToken),
            StorefrontCodes.ChatActions.EstimateDelivery => await deliveryEstimateService.HandleAsync(widget, session, request, cancellationToken),
            StorefrontCodes.ChatActions.ShowCombination => await combinationViewService.HandleAsync(widget, session, request, cancellationToken),
            StorefrontCodes.ChatActions.RequestOperator => await operatorRequestService.HandleAsync(widget, session, cancellationToken),
            StorefrontCodes.ChatActions.CreateLead => await leadService.HandleAsync(widget, session, request, client, cancellationToken),
            StorefrontCodes.ChatActions.StopCartReminders => await cartResumeService.StopAsync(session, cancellationToken),
            _ when orderStatusService.CanHandle(action) => await orderStatusService.HandleAsync(action, widget, session, request, client, cancellationToken),
            _ => await ExecuteOrderActionAsync(action, widget, session, request, client, cancellationToken),
        };

        // Düğme işlemi de oturum sınırına sayılır (sınırsız kayıt birikmesin).
        session.MessageCount++;
        Touch(session, DateTime.UtcNow);
        var coupon = await OfferCouponAsync(widget, session, result.Card, cancellationToken);
        var reply = await AnswerFoundOrderAsync(action, widget, session, request, result.Card, cancellationToken)
            ?? new StorefrontAssistantReply(result.Text, coupon is null ? [result.Card] : [result.Card, coupon]);
        var answer = await messageWriter.AddAsync(session, reply.Text, reply.Cards, footer: widget.MessageFooter);

        return ToSendResponse(widget, session, result.VisitorMessage, answer) with
        {
            SiteCart = ChangesCart(result.Card) ? await cartService.GetSiteLinesAsync(session, cancellationToken) : null,
        };
    }

    /// <summary>
    /// Sepeti değiştiren ya da siparişle kapatan işlem: widget sitenin sepetini de günceller ki müşteri sitede gezerken ve ödeme
    /// sayfasında aynı ürünleri görsün.
    /// </summary>
    private static bool ChangesCart(StorefrontChatCard card)
        => card is StorefrontCartAddedCard or StorefrontCartCard or StorefrontSiteCheckoutCard or StorefrontOrderResultCard;

    /// <summary>
    /// Ziyaretçi "ne zaman kargoya verilir" diye sorup siparişini karttaki formla bulduysa soru cevapsız kalmasın: asistan siparişe
    /// göre cevaplar. İptal ve iadede kartın kendi metni vardır. Asistan cevap vermeyecekse (temsilci devraldı, kredi bitti) ya da
    /// süresinde veremediyse null; sipariş hazır metniyle gösterilir.
    /// </summary>
    private async Task<StorefrontAssistantReply?> AnswerFoundOrderAsync(
        string action, StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, StorefrontChatCard card, CancellationToken cancellationToken)
    {
        if (action is not (StorefrontCodes.ChatActions.RequestOrderCode or StorefrontCodes.ChatActions.VerifyOrderCode
                or StorefrontCodes.ChatActions.VerifyOrderPhone)
            || request.Intent != StorefrontOrderIntent.View
            || card is not StorefrontOrderStatusCard found
            || session.IsAiPaused)
            return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(FoundOrderAnswerTimeout);
        try
        {
            return await aiCreditService.HasCreditAsync(session.CompanyId, AppCodes.StorefrontAssistant, timeout.Token)
                ? await assistantService.ReplyToFoundOrderAsync(widget, session, found, timeout.Token)
                : null;
        }
        // Ziyaretçi sayfayı kapatsa da sipariş kartı kaydedilir: kullanılan kod ikinci kez girilemez.
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Sepeti gösteren işlemden sonra sepet ayardaki tutara ulaştıysa kuponu da gösterir.</summary>
    private async Task<StorefrontCouponCard?> OfferCouponAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatCard card, CancellationToken cancellationToken)
    {
        decimal? cartTotal = card switch
        {
            StorefrontCartAddedCard added => added.CartTotal,
            StorefrontCartCard cart => cart.Total,
            _ => null,
        };
        return cartTotal is { } total ? await couponService.OfferForCartAsync(widget, session, total, cancellationToken) : null;
    }

    /// <summary>Sepet ve sipariş düğmeleri; sipariş tamamlama adımları (müşteri, doğrulama, adres, ödeme, onay) ayrı serviste.</summary>
    private async Task<StorefrontActionResult> ExecuteOrderActionAsync(
        string action, StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request,
        StorefrontClientContext client, CancellationToken cancellationToken)
    {
        // Düğmeler widget'ta gösterilmez; önbellekte kalmış eski widget ya da site değişmeden önceki kart gönderebilir.
        if (!await CanOrderAsync(widget, cancellationToken))
            throw StorefrontErrors.OrderingNotAvailable;

        return checkoutService.CanHandle(action)
            ? await checkoutService.HandleAsync(action, widget, session, request, client, cancellationToken)
            : await ExecuteCartActionAsync(action, widget, session, request, cancellationToken);
    }

    private async Task<StorefrontActionResult> ExecuteCartActionAsync(
        string action, StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken)
        => action switch
        {
            StorefrontCodes.ChatActions.AddToCart => await AddToCartAsync(widget, session, request, cancellationToken),
            StorefrontCodes.ChatActions.ViewCart => CartResult(await cartService.GetCartAsync(session, cancellationToken), "Sepetiniz:"),
            StorefrontCodes.ChatActions.UpdateCartQuantity => CartResult(
                await cartService.UpdateQuantityAsync(widget, session, RequireLineId(request), request.Quantity ?? -1, cancellationToken),
                "Sepetiniz güncellendi."),
            StorefrontCodes.ChatActions.RemoveFromCart => CartResult(
                await cartService.RemoveAsync(session, RequireLineId(request), cancellationToken),
                "Ürün sepetinizden çıkarıldı."),
            _ => throw StorefrontErrors.ActionInvalid(action),
        };

    private async Task<StorefrontActionResult> AddToCartAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw StorefrontErrors.ProductNotFound;

        var card = await cartService.AddAsync(widget, session, request.ProductId, request.VariantId, request.Quantity ?? 1, cancellationToken);
        return new StorefrontActionResult("Ürün sepetinize eklendi.", await AddSuggestionsAsync(widget, session, card, request.ProductId, cancellationToken));
    }

    /// <summary>Kartın altındaki öneriler: mağazanın kendi tanımladığı kombin önce gelir, kombini olmayan üründe birlikte alınanlara bakılır.</summary>
    private async Task<StorefrontCartAddedCard> AddSuggestionsAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCartAddedCard card, string productId, CancellationToken cancellationToken)
    {
        var combination = await combinationService.SuggestAsync(widget, session.Id, productId, cancellationToken);
        if (combination.Count > 0)
            return card with { Suggestions = combination, IsCombination = true };

        var pairs = await productPairService.SuggestAsync(widget, session.Id, productId, cancellationToken);
        return pairs.Count > 0 ? card with { Suggestions = pairs } : card;
    }

    private static StorefrontActionResult CartResult(StorefrontCartCard cart, string text)
        => new(cart.Lines.Count == 0 ? "Sepetiniz boş." : text, cart);

    private static Guid RequireLineId(StorefrontChatActionRequest request)
        => request.LineId is { } id && id != Guid.Empty ? id : throw StorefrontErrors.CartLineNotFound;

    /// <summary>Ziyaretçinin fotoğrafını doğrular, temizler ve saklar. Mağazada ya da sunucuda kapalıysa fotoğraf kabul edilmez.</summary>
    private async Task<StorefrontVisitorPhoto> ReadPhotoAsync(
        StorefrontWidget widget, StorefrontChatSession session, string base64, CancellationToken cancellationToken)
    {
        if (!CanSendPhoto(widget))
            throw StorefrontErrors.PhotoUnavailable;

        var sentCount = await messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.RoleCode == StorefrontCodes.MessageRoles.Visitor
                && m.CardsJson != null && m.CardsJson.Contains(StorefrontConversationRules.PhotoCardMarker), tracking: false)
            .CountAsync(cancellationToken);
        if (sentCount >= _options.MaxPhotosPerSession)
            throw StorefrontErrors.PhotoLimitReached;

        var photo = photoService.Read(base64);
        return photo with { Url = await photoService.StoreAsync(session.CompanyId, session.Id, photo, cancellationToken) };
    }

    /// <summary>
    /// Ziyaretçinin PDF'ini (örn. havale dekontu) doğrular ve saklar; temsilci Sohbetler'den açar, asistan içeriğini okumaz.
    /// Dosya gönderme düğmesi fotoğrafla ortaktır: mağaza fotoğrafı kapattıysa PDF de kabul edilmez.
    /// </summary>
    private async Task<StorefrontAttachmentCard> StoreDocumentAsync(
        StorefrontWidget widget, StorefrontChatSession session, SendStorefrontChatMessageRequest request, CancellationToken cancellationToken)
    {
        if (!CanSendPhoto(widget))
            throw StorefrontErrors.PhotoUnavailable;

        var sentCount = await messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.RoleCode == StorefrontCodes.MessageRoles.Visitor
                && m.CardsJson != null && m.CardsJson.Contains(StorefrontConversationRules.AttachmentCardMarker), tracking: false)
            .CountAsync(cancellationToken);
        if (sentCount >= _options.MaxDocumentsPerSession)
            throw StorefrontErrors.DocumentLimitReached;

        var data = StorefrontBase64.Decode(request.Document, _options.MaxDocumentBytes, out var isTooLarge);
        if (isTooLarge)
            throw StorefrontErrors.DocumentTooLarge(_options.MaxDocumentBytes / (1024 * 1024));
        if (data is null || !data.AsSpan().StartsWith("%PDF"u8))
            throw StorefrontErrors.DocumentInvalid;

        var name = request.DocumentName?.Trim() ?? string.Empty;
        if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            name = $"{(name.Length > 0 ? name : "belge")}.pdf";
        using var content = new MemoryStream(data, writable: false);
        return await attachmentService.StoreAsync(session.CompanyId, session.Id, new StorefrontAttachmentFile(name, data.Length, content), cancellationToken);
    }

    /// <summary>
    /// Ziyaretçinin sesli mesajını doğrular, saklar ve yazıya döker. Dökülemeyen kayıt da kaydedilir: temsilci dinleyebilir,
    /// asistan yazmasını ister. Sesli mesaj mağazada ya da yazıya dökme sunucuda kapalıysa ses kabul edilmez.
    /// </summary>
    private async Task<(StorefrontVoiceCard Card, string? Transcript)> ReadVoiceAsync(
        StorefrontWidget widget, StorefrontChatSession session, SendStorefrontChatMessageRequest request, CancellationToken cancellationToken)
    {
        if (!await CanSendVoiceAsync(widget, cancellationToken))
            throw StorefrontErrors.VoiceUnavailable;

        var recording = voiceService.Read(request.Voice, request.VoiceSeconds);
        var sentCount = await messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.RoleCode == StorefrontCodes.MessageRoles.Visitor
                && m.CardsJson != null && m.CardsJson.Contains(StorefrontConversationRules.VoiceCardMarker), tracking: false)
            .CountAsync(cancellationToken);
        if (sentCount >= _options.MaxVoicesPerSession)
            throw StorefrontErrors.VoiceLimitReached;

        var url = await voiceService.StoreAsync(session.CompanyId, session.Id, recording, cancellationToken);
        var transcript = await voiceService.TranscribeAsync(session.CompanyId, session.Id, userId: null, recording, cancellationToken);
        return (new StorefrontVoiceCard(url, recording.DurationSeconds), transcript);
    }

    /// <summary>
    /// Mesaj yazılırken baktığı yerin kartı: sohbette detayı açık olan ürün, yoksa sitede bulunduğu ürün sayfasının ürünü, o da
    /// değilse sayfanın kendisi. Sayfa bilinmiyorsa (önbellekteki eski widget, panelin önizlemesi) null.
    /// </summary>
    private async Task<StorefrontChatCard?> FindViewedAsync(
        StorefrontWidget widget, SendStorefrontChatMessageRequest request, StorefrontClientContext client, CancellationToken cancellationToken)
    {
        var opened = await productService.FindSummaryAsync(widget.CompanyExtensionId, request.ProductId, cancellationToken);
        var pagePath = StorefrontDomainRules.IsPanelOrigin(client.Origin, _options.PanelOrigins) ? null : request.PagePath;
        var product = opened ?? await productService.FindByPagePathAsync(widget.CompanyExtensionId, pagePath, cancellationToken);
        return product is null
            ? ToPageCard(widget, pagePath, request.PageTitle)
            : new StorefrontViewedProductCard(
                product.ProductId,
                product.Name,
                StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
                StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains),
                IsPage: opened is null);
    }

    private static StorefrontPageCard? ToPageCard(StorefrontWidget widget, string? pagePath, string? pageTitle)
    {
        if (StorefrontProductReference.ParsePagePath(pagePath) is not { } path)
            return null;

        var title = string.Join(' ', (pageTitle ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return new StorefrontPageCard(
            Truncate(title.Length > 0 ? title : path, MaxPageTitleLength)!,
            StorefrontDomainRules.PageUrl(path, widget.AllowedDomains));
    }

    /// <summary>
    /// Mesai dışıysa ziyaretçiye mesai bilgisini yazar (bir kapalı sürede bir kez); mesai içindeyse ya da ayar kapalıysa null.
    /// </summary>
    private async Task<StorefrontChatMessage?> AddOutOfHoursNoticeAsync(StorefrontWidget widget, StorefrontChatSession session)
    {
        var now = DateTime.UtcNow;
        var workingHours = StorefrontWorkingHours.For(widget);
        if (workingHours is null || workingHours.IsOpen(now)
            || session.OutOfHoursNoticeDate is { } sent && workingHours.IsSameClosedPeriod(sent, now))
            return null;

        session.OutOfHoursNoticeDate = now;
        return await AddNoticeAsync(session, workingHours.OutOfHoursText(now), now);
    }

    /// <summary>Ekibin cevap vereceğini yazar; ziyaretçinin son gördüğü cevap zaten buysa tekrarlanmaz (null).</summary>
    private async Task<StorefrontChatMessage?> AddWaitingOperatorNoticeAsync(StorefrontChatSession session)
    {
        return await GetLastAnswerAsync(session.Id) == WaitingOperatorText
            ? null
            : await AddNoticeAsync(session, WaitingOperatorText, DateTime.UtcNow);
    }

    /// <summary>Ziyaretçinin son gördüğü cevap (asistan, temsilci ya da bilgi mesajı).</summary>
    private Task<string?> GetLastAnswerAsync(Guid sessionId, CancellationToken cancellationToken = default)
        => messageRepository
            .GetWhere(m => m.SessionId == sessionId && m.RoleCode != StorefrontCodes.MessageRoles.Visitor, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Select(m => m.Content)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Ziyaretçiye bilgi mesajı yazar: temsilci mesajıdır ama göndereni yoktur. Oturumun özetine işlenmez; son mesaj
    /// ziyaretçinin kalır, sohbet panelde "Cevap Bekleyen"den düşmez.
    /// </summary>
    private async Task<StorefrontChatMessage> AddNoticeAsync(StorefrontChatSession session, string text, DateTime now)
    {
        var notice = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Operator,
            Content = text,
            DeliveredDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(notice);
        session.UpdatedDate = now;
        await messageRepository.SaveChangesAsync();
        await messageWriter.NotifyAsync(session, notice);
        return notice;
    }

    /// <inheritdoc />
    public async Task<SendStorefrontChatMessageResponse> GetHistoryAsync(StorefrontChatHistoryRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        // Widget sohbet açıkken yoklar; panelde "çevrimiçi" bu tarihle gösterilir. Oturumun süresi uzatılmaz.
        var isSeen = StorefrontConversationRules.AdvanceVisitorRead(session, request.ReadUntil, now);
        if (isSeen || StorefrontConversationRules.ShouldWriteLastSeen(session.LastSeenDate, now))
        {
            session.LastSeenDate = now;
            await sessionRepository.SaveChangesAsync();
        }
        if (isSeen)
        {
            await MarkMessagesReadAsync(session, now, cancellationToken);
            await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(
                session.Id, StorefrontCodes.ActivityKinds.Seen, null, session.VisitorReadDate));
        }

        if (request.After is not { } after)
            return new SendStorefrontChatMessageResponse(await GetRecentMessagesAsync(session.Id, cancellationToken),
                IsBlocked: session.IsBlocked, IsRecognized: session.IsCustomerRecognized);

        var messages = await GetMessagesAfterAsync(session.Id, after, cancellationToken);
        if (messages.Any(m => m.Role != StorefrontConversationRules.RoleName(StorefrontCodes.MessageRoles.Visitor)))
            await MarkMessagesDeliveredAsync(session, now, cancellationToken);

        return new SendStorefrontChatMessageResponse(
            messages,
            await GetRecentAsync(session.Id, cancellationToken),
            typingTracker.IsOperatorTyping(session.Id),
            session.IsBlocked,
            session.IsCustomerRecognized);
    }

    /// <summary>Ziyaretçinin gördüğü cevapların görülme anını yazar (önceden görülenlerin saati değişmez).</summary>
    private Task MarkMessagesReadAsync(StorefrontChatSession session, DateTime now, CancellationToken cancellationToken)
        => messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.RoleCode != StorefrontCodes.MessageRoles.Visitor
                && m.ReadDate == null && m.CreatedDate <= session.VisitorReadDate, tracking: false)
            .ExecuteUpdateAsync(update => update
                .SetProperty(m => m.ReadDate, now)
                .SetProperty(m => m.DeliveredDate, m => m.DeliveredDate ?? now), cancellationToken);

    /// <summary>Temsilcinin yazdığı mesajlar tarayıcıya yeni ulaştıysa anını yazar ve açık panel ekranlarına bildirir.</summary>
    private async Task MarkMessagesDeliveredAsync(StorefrontChatSession session, DateTime now, CancellationToken cancellationToken)
    {
        var count = await messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.RoleCode != StorefrontCodes.MessageRoles.Visitor && m.DeliveredDate == null, tracking: false)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.DeliveredDate, now), cancellationToken);
        if (count > 0)
        {
            await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(
                session.Id, StorefrontCodes.ActivityKinds.Delivered, null));
        }
    }

    /// <inheritdoc />
    public async Task<StorefrontChatReactionResponse> SetReactionAsync(SetStorefrontChatReactionRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var emoji = StorefrontConversationRules.ReadReaction(request.Emoji);
        var (session, message) = await FindAnswerAsync(request.PublicKey, request.SessionToken, request.MessageId, client, cancellationToken);
        EnsureNotBlocked(session);

        if (message.VisitorReaction != emoji)
        {
            message.VisitorReaction = emoji;
            message.UpdatedDate = DateTime.UtcNow;
            await messageRepository.SaveChangesAsync();
            // Açık panel ekranları sohbeti yeniden okur: mesajı yazan temsilcinin adı burada bilinmez
            await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));
        }

        return new StorefrontChatReactionResponse(message.Id, message.VisitorReaction);
    }

    /// <inheritdoc />
    public async Task<StorefrontLinkPreviewResponse?> GetLinkPreviewAsync(StorefrontChatLinkPreviewRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var (_, message) = await FindAnswerAsync(request.PublicKey, request.SessionToken, request.MessageId, client, cancellationToken);
        // Yalnız temsilcinin yazdığı bağlantı açılır; ziyaretçinin verdiği adrese müşteri ucundan istek gönderilmez
        return message.RoleCode == StorefrontCodes.MessageRoles.Operator
            ? await linkPreviewService.GetAsync(message.Content, cancellationToken)
            : null;
    }

    /// <summary>Ziyaretçinin kendi sohbetindeki bir cevap (asistan ya da temsilci); kendi mesajı bulunamadı sayılır.</summary>
    private async Task<(StorefrontChatSession Session, StorefrontChatMessage Message)> FindAnswerAsync(
        string? publicKey, string? sessionToken, Guid messageId, StorefrontClientContext client, CancellationToken cancellationToken)
    {
        var widget = await ResolveWidgetAsync(publicKey, client, cancellationToken);
        var session = await FindActiveSessionAsync(widget.Id, sessionToken, DateTime.UtcNow, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;
        var message = await messageRepository
            .GetWhere(m => m.Id == messageId && m.SessionId == session.Id && m.RoleCode != StorefrontCodes.MessageRoles.Visitor)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.ReactionMessageNotFound;
        return (session, message);
    }

    /// <inheritdoc />
    public async Task NotifyTypingAsync(StorefrontChatTypingRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        // Mesajı da telefonu da olmayan sohbet panelde listelenmez (StorefrontChatSession.IsListed)
        if (session.IsBlocked || (session.LastMessageDate is null && session.VisitorPhone is null))
            return;
        await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.Typing, null));
    }

    /// <inheritdoc />
    public async Task<StorefrontChatRatingResponse> RateAsync(RateStorefrontChatRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        if (request.Score is < StorefrontConversationRules.MinRatingScore or > StorefrontConversationRules.MaxRatingScore)
            throw StorefrontErrors.RatingScoreInvalid(StorefrontConversationRules.MinRatingScore, StorefrontConversationRules.MaxRatingScore);
        var comment = StorefrontContactRules.Optional(request.Comment, "Yorum", StorefrontConversationRules.MaxRatingCommentLength);

        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;
        if (session.MessageCount == 0)
            throw StorefrontErrors.RatingNotAvailable;

        session.RatingScore = (byte)request.Score;
        session.RatingComment = comment;
        session.RatedDate = now;
        session.LastSeenDate = now;
        session.UpdatedDate = now;
        await sessionRepository.SaveChangesAsync();
        // Açık panel ekranları sohbeti yeniden okur; puan sohbete mesaj olarak yazılmaz.
        await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));

        return new StorefrontChatRatingResponse(request.Score, comment);
    }

    /// <inheritdoc />
    public async Task<StorefrontMessageFeedbackResponse> SetFeedbackAsync(SetStorefrontMessageFeedbackRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;
        // Yalnız bu sohbetin AI cevabı değerlendirilir; temsilcinin ve ziyaretçinin mesajı değerlendirilmez.
        var message = await messageRepository
            .GetWhere(m => m.Id == request.MessageId && m.SessionId == session.Id && m.RoleCode == StorefrontCodes.MessageRoles.Assistant)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.FeedbackMessageNotFound;

        if (message.IsLiked != request.IsLiked)
        {
            message.IsLiked = request.IsLiked;
            message.UpdatedDate = now;
            session.LastSeenDate = now;
            await messageRepository.SaveChangesAsync();
            // Açık panel ekranları sohbeti yeniden okur.
            await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));
        }

        return new StorefrontMessageFeedbackResponse(message.Id, message.IsLiked);
    }

    /// <inheritdoc />
    public async Task RecordClickAsync(StorefrontClickRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        // Denemenin tıklamaları Tıklama Verileri'ne sayılmaz (panelin önizlemesi de saymaz)
        if (widget.IsTestMode)
            return;
        await clickService.RecordAsync(widget, request, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RecordSiteOrderAsync(StorefrontSiteOrderRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        // Test modunda da kabul edilir: daha önce sohbet etmiş müşterinin siteden verdiği sipariş sohbete bağlanmaya devam eder
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken, allowUntested: true);
        await attributionService.RecordSiteOrderAsync(widget, request, cancellationToken);
    }

    private static StorefrontChatRatingResponse? ToRating(StorefrontChatSession session)
        => session.RatingScore is { } score ? new StorefrontChatRatingResponse(score, session.RatingComment) : null;

    /// <summary>Duran son mesajların kimlikleri (en fazla HistoryLimit); widget ekranındaki silinmiş mesajı bununla bulur.</summary>
    private async Task<StorefrontRecentMessages> GetRecentAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var recent = await messageRepository
            .GetWhere(m => m.SessionId == sessionId, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(_options.HistoryLimit)
            .Select(m => new { m.Id, m.CreatedDate, m.EditedDate, m.OperatorReaction, Text = m.EditedDate == null ? null : m.Content })
            .ToListAsync(cancellationToken);

        return new StorefrontRecentMessages(
            recent.Select(m => m.Id).ToList(),
            recent.Count < _options.HistoryLimit ? null : recent[^1].CreatedDate,
            recent
                .Where(m => m.EditedDate != null || m.OperatorReaction != null)
                .Select(m => new StorefrontMessageChange(m.Id, m.Text, m.EditedDate, m.OperatorReaction))
                .ToList());
    }

    /// <summary>
    /// Anahtarın aktif bir widget'a ait olduğunu ve isteğin izinli bir siteden geldiğini doğrular. Üç durumda da
    /// aynı hata döner; hangi anahtarın var olduğu dışarı sızmaz. Test modundaki widget test bayrağı taşımayan isteği de
    /// aynı hatayla reddeder (allowUntested: yalnız config, ziyaretçiye "gösterme" cevabı verir).
    /// </summary>
    private async Task<StorefrontWidget> ResolveWidgetAsync(
        string? publicKey, StorefrontClientContext client, CancellationToken cancellationToken, bool allowUntested = false)
    {
        var key = publicKey?.Trim();
        if (string.IsNullOrEmpty(key))
            throw StorefrontErrors.WidgetUnavailable;

        var widget = await widgetRepository
            .GetWhere(w => w.PublicKey == key && w.IsActive, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.WidgetUnavailable;

        if (!StorefrontDomainRules.IsOriginAllowed(client.Origin, widget.AllowedDomains, _options.PanelOrigins))
        {
            logger.LogWarning("Storefront widget izinsiz siteden çağrıldı: WidgetId={WidgetId}, Origin={Origin}", widget.Id, client.Origin);
            throw StorefrontErrors.WidgetUnavailable;
        }

        if (!allowUntested && IsHiddenByTestMode(widget, client))
            throw StorefrontErrors.WidgetUnavailable;

        return widget;
    }

    /// <summary>Asistan test modunda ve istek test bayrağı taşımıyor: sitenin sıradan ziyaretçisi.</summary>
    private static bool IsHiddenByTestMode(StorefrontWidget widget, StorefrontClientContext client)
        => widget.IsTestMode && !client.IsTest;

    private async Task<StorefrontChatSession?> FindActiveSessionAsync(Guid widgetId, string? token, DateTime now, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var hash = StorefrontTokens.Hash(token.Trim());
        return await sessionRepository
            .GetWhere(s => s.TokenHash == hash && s.WidgetId == widgetId && s.ExpireDate > now)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<List<StorefrontChatMessageResponse>> GetRecentMessagesAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var messages = await messageRepository
            .GetWhere(m => m.SessionId == sessionId, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(_options.HistoryLimit)
            .ToListAsync(cancellationToken);

        return await ToResponsesAsync(sessionId, messages.OrderBy(m => m.CreatedDate).ToList(), cancellationToken);
    }

    /// <summary>Verilen tarihten sonra yazılan mesajlar (eskiden yeniye; en fazla HistoryLimit).</summary>
    private async Task<List<StorefrontChatMessageResponse>> GetMessagesAfterAsync(Guid sessionId, DateTime after, CancellationToken cancellationToken)
    {
        var messages = await messageRepository
            .GetWhere(m => m.SessionId == sessionId && m.CreatedDate > after, tracking: false)
            .OrderBy(m => m.CreatedDate)
            .Take(_options.HistoryLimit)
            .ToListAsync(cancellationToken);

        return await ToResponsesAsync(sessionId, messages, cancellationToken);
    }

    /// <summary>Mesajları alıntılarıyla birlikte döner.</summary>
    private async Task<List<StorefrontChatMessageResponse>> ToResponsesAsync(Guid sessionId, List<StorefrontChatMessage> messages, CancellationToken cancellationToken)
    {
        var quotes = await StorefrontMessageQuotes.LoadAsync(messageRepository, sessionId, messages, cancellationToken);
        return messages.Select(m => ToResponse(m) with { ReplyTo = StorefrontMessageQuotes.Find(m, quotes) }).ToList();
    }

    /// <summary>Oturumun son etkinliğini yazar ve süresini ileri alır (kayan süre).</summary>
    private void Touch(StorefrontChatSession session, DateTime now)
    {
        session.LastActivityDate = now;
        session.LastSeenDate = now;
        session.ExpireDate = now.AddDays(_options.SessionLifetimeDays);
        session.UpdatedDate = now;
    }

    private static StorefrontChatMessageResponse ToResponse(StorefrontChatMessage m) => new(
        m.Id,
        StorefrontConversationRules.RoleName(m.RoleCode),
        m.Content,
        StorefrontConversationRules.ParseCards(m.CardsJson),
        m.CreatedDate,
        m.IsLiked,
        VisitorReaction: m.VisitorReaction,
        OperatorReaction: m.OperatorReaction,
        EditedDate: m.EditedDate);

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? null : value.Length <= maxLength ? value : value[..maxLength];
}
