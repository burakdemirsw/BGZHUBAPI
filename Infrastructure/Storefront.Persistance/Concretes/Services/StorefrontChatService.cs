using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Order;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public class StorefrontChatService(
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontAssistantService assistantService,
    IStorefrontChatPhotoService photoService,
    IStorefrontCartService cartService,
    IStorefrontCheckoutService checkoutService,
    IStorefrontMemberService memberService,
    IStorefrontProductService productService,
    IStorefrontGeographyService geographyService,
    IStorefrontShortcutService shortcutService,
    IStorefrontClickService clickService,
    IStorefrontChatNotifier notifier,
    IStorefrontTypingTracker typingTracker,
    IStorefrontPushNotifier pushNotifier,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontChatService> logger) : IStorefrontChatService
{
    private const int MaxOriginLength = 200;
    private const int MaxIpLength = 45;
    private const int MaxUserAgentLength = 400;

    /// <summary>Kartlar CardsJson'a camelCase yazılır; widget aynı biçimi okur.</summary>
    private static readonly JsonSerializerOptions CardJson = new(JsonSerializerDefaults.Web);

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<StorefrontChatConfigResponse> GetConfigAsync(StorefrontChatConfigRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var (isVisible, changesInSeconds) = StorefrontWorkingHours.GetVisibility(widget, DateTime.UtcNow);
        return new StorefrontChatConfigResponse(
            widget.Title, widget.WelcomeMessage, widget.Position, widget.AccentColor,
            widget.IsLauncherTextEnabled ? widget.LauncherText : null, photoService.IsEnabled,
            isVisible, changesInSeconds, await shortcutService.GetButtonsAsync(widget, cancellationToken), widget.ThemeCode,
            widget.PrivacyNoticeUrl);
    }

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
                    NeedsPhone(widget, existing), StorefrontWorkingHours.For(widget)?.GetInfo(now), ToRating(existing), existing.IsBlocked);
            }
        }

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

        return new StorefrontChatSessionResponse(token, session.ExpireDate, true, [], NeedsPhone(widget, session),
            StorefrontWorkingHours.For(widget)?.GetInfo(now));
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
        await ApplyPhoneBlockAsync(session, cancellationToken);
        Touch(session, now);
        await sessionRepository.SaveChangesAsync();

        // Numara sitede kayıtlıysa sohbet o üyeyle sürer; site cevap vermese de telefon kaydedilmiştir.
        var recognized = session.IsCustomerRecognized || await memberService.RecognizeAsync(widget, session, client.Ip, cancellationToken);
        return new StorefrontChatPhoneResponse(StorefrontContactRules.FormatMobile(phone), recognized);
    }

    /// <summary>Engellenen kişi yeni bir sohbet açıp aynı telefonu yazarsa yeni sohbeti de engellenir.</summary>
    private async Task ApplyPhoneBlockAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        if (session.IsBlocked)
            return;

        var block = await sessionRepository
            .GetWhere(s => s.CompanyId == session.CompanyId && s.IsBlocked && s.VisitorPhone == session.VisitorPhone, tracking: false)
            .Select(s => new { s.BlockedByUserId, s.BlockedDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (block is null)
            return;

        session.IsBlocked = true;
        session.BlockedByUserId = block.BlockedByUserId;
        session.BlockedDate = block.BlockedDate;
    }

    private static void EnsureNotBlocked(StorefrontChatSession session)
    {
        if (session.IsBlocked)
            throw StorefrontErrors.VisitorNotAllowed;
    }

    /// <inheritdoc />
    public async Task<StorefrontAddressOptionsResponse> GetAddressOptionsAsync(StorefrontAddressOptionsRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        return new StorefrontAddressOptionsResponse(await geographyService.GetOptionsAsync(request.City, request.District, cancellationToken));
    }

    /// <summary>
    /// Widget'ta "sohbetten önce telefon" açıksa ve oturumda telefon yoksa ziyaretçi önce başlangıç formunu doldurmalı. Ad
    /// soyad aynı formdadır; yalnız adı eksik olan (eski) oturum durdurulmaz.
    /// </summary>
    private static bool NeedsPhone(StorefrontWidget widget, StorefrontChatSession session)
        => widget.IsPhoneRequiredBeforeChat && string.IsNullOrEmpty(session.VisitorPhone);

    private static void EnsurePhone(StorefrontWidget widget, StorefrontChatSession session)
    {
        if (NeedsPhone(widget, session))
            throw StorefrontErrors.PhoneRequiredBeforeChat;
    }

    /// <inheritdoc />
    public async Task<SendStorefrontChatMessageResponse> SendMessageAsync(SendStorefrontChatMessageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var text = request.Text?.Trim() ?? string.Empty;
        var hasPhoto = !string.IsNullOrWhiteSpace(request.Photo);
        if (text.Length == 0 && !hasPhoto)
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

        var photo = hasPhoto ? await ReadPhotoAsync(session, request.Photo!, cancellationToken) : null;
        var cards = new List<StorefrontChatCard>();
        if (await FindViewedProductAsync(widget, request.ProductId, cancellationToken) is { } viewedProduct)
            cards.Add(viewedProduct);
        if (photo is not null)
            cards.Add(new StorefrontPhotoCard(photo.Url));

        var message = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Visitor,
            Content = text,
            CardsJson = cards.Count == 0 ? null : SerializeCards(cards),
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
        await NotifyMessageAsync(session, message);
        // Ziyaretçi sayfayı hemen kapatsa da bildirim gider; sessize alınan sohbette gitmez
        if (!session.IsMuted)
        {
            await pushNotifier.NotifyMessageReceivedAsync(
                new StorefrontMessagePush(session.CompanyId, session.Id, session.VisitorName,
                    StorefrontConversationRules.Preview(message.Content, message.CardsJson), session.IsAiPaused),
                CancellationToken.None);
        }

        // Temsilci sohbeti devraldıysa AI cevap vermez; temsilcinin cevabını widget yoklayarak alır. Mesai dışındaysa
        // ziyaretçi cevapsız kalmasın diye ne zaman dönüleceği yazılır.
        if (session.IsAiPaused)
        {
            var notice = await AddOutOfHoursNoticeAsync(widget, session);
            return new SendStorefrontChatMessageResponse(notice is null ? [ToResponse(message)] : [ToResponse(message), ToResponse(notice)]);
        }

        var reply = await assistantService.ReplyAsync(widget, session, photo, cancellationToken);
        var answer = await AddAssistantMessageAsync(session, reply.Text, reply.Cards);

        return new SendStorefrontChatMessageResponse([ToResponse(message), ToResponse(answer)]);
    }

    /// <inheritdoc />
    public async Task<SendStorefrontChatMessageResponse> ExecuteActionAsync(StorefrontChatActionRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var now = DateTime.UtcNow;
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, now, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        EnsureNotBlocked(session);
        EnsurePhone(widget, session);
        if (session.MessageCount >= _options.MaxMessagesPerSession)
            throw StorefrontErrors.SessionMessageLimitReached;

        // Sipariş tamamlama adımları (müşteri, doğrulama, adres, ödeme, onay) ayrı serviste; burada sepet işlemleri.
        var action = request.Action?.Trim().ToLowerInvariant() ?? string.Empty;
        var result = checkoutService.CanHandle(action)
            ? await checkoutService.HandleAsync(action, widget, session, request, client, cancellationToken)
            : await ExecuteCartActionAsync(action, widget, session, request, cancellationToken);

        // Düğme işlemi de oturum sınırına sayılır (sınırsız kayıt birikmesin).
        session.MessageCount++;
        Touch(session, DateTime.UtcNow);
        var answer = await AddAssistantMessageAsync(session, result.Text, [result.Card]);

        return new SendStorefrontChatMessageResponse([ToResponse(answer)]);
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
        return new StorefrontActionResult("Ürün sepetinize eklendi.", card);
    }

    private static StorefrontActionResult CartResult(StorefrontCartCard cart, string text)
        => new(cart.Lines.Count == 0 ? "Sepetiniz boş." : text, cart);

    private static Guid RequireLineId(StorefrontChatActionRequest request)
        => request.LineId is { } id && id != Guid.Empty ? id : throw StorefrontErrors.CartLineNotFound;

    /// <summary>Ziyaretçinin fotoğrafını doğrular, temizler ve saklar. Sunucuda resimle arama kapalıysa fotoğraf kabul edilmez.</summary>
    private async Task<StorefrontVisitorPhoto> ReadPhotoAsync(StorefrontChatSession session, string base64, CancellationToken cancellationToken)
    {
        if (!photoService.IsEnabled)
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

    /// <summary>Mesaj yazılırken detayı açık olan ürünün kartı; ürün mağazanın dizininde yoksa null (mesaj yine gider).</summary>
    private async Task<StorefrontViewedProductCard?> FindViewedProductAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken)
    {
        var product = await productService.FindSummaryAsync(widget.CompanyExtensionId, productId, cancellationToken);
        return product is null
            ? null
            : new StorefrontViewedProductCard(
                product.ProductId,
                product.Name,
                StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
                StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains));
    }

    private static string SerializeCards(IReadOnlyList<StorefrontChatCard> cards) => JsonSerializer.Serialize(cards, CardJson);

    /// <summary>Asistan mesajını kartlarıyla kaydeder (oturumdaki bekleyen değişikliklerle birlikte).</summary>
    private async Task<StorefrontChatMessage> AddAssistantMessageAsync(StorefrontChatSession session, string text, IReadOnlyList<StorefrontChatCard> cards)
    {
        var now = DateTime.UtcNow;
        var message = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Assistant,
            Content = text,
            CardsJson = cards.Count == 0 ? null : SerializeCards(cards),
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(message);
        session.UpdatedDate = now;
        StorefrontConversationRules.ApplyMessage(session, message);
        await messageRepository.SaveChangesAsync();
        await NotifyMessageAsync(session, message);
        return message;
    }

    /// <summary>
    /// Mesai dışıysa ziyaretçiye mesai bilgisini yazar (bir kapalı sürede bir kez); mesai içindeyse ya da ayar kapalıysa null.
    /// Mesaj temsilci mesajıdır ama göndereni yoktur. Oturumun özetine işlenmez: son mesaj ziyaretçinin kalır, sohbet panelde
    /// "Cevap Bekleyen"den düşmez.
    /// </summary>
    private async Task<StorefrontChatMessage?> AddOutOfHoursNoticeAsync(StorefrontWidget widget, StorefrontChatSession session)
    {
        var now = DateTime.UtcNow;
        var workingHours = StorefrontWorkingHours.For(widget);
        if (workingHours is null || workingHours.IsOpen(now)
            || session.OutOfHoursNoticeDate is { } sent && workingHours.IsSameClosedPeriod(sent, now))
            return null;

        var notice = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Operator,
            Content = workingHours.OutOfHoursText(now),
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(notice);
        session.OutOfHoursNoticeDate = now;
        session.UpdatedDate = now;
        await messageRepository.SaveChangesAsync();
        await NotifyMessageAsync(session, notice);
        return notice;
    }

    /// <summary>Şirketin açık panel ekranlarına yeni mesajı iletir (Sohbetler ekranı canlı güncellenir).</summary>
    private Task NotifyMessageAsync(StorefrontChatSession session, StorefrontChatMessage message)
        => notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(
            session.Id,
            StorefrontCodes.ActivityKinds.Message,
            StorefrontConversationRules.ToMessageResponse(message, NoUserNames),
            IsMuted: session.IsMuted));

    /// <summary>Widget'tan yazılan mesajlarda temsilci adı yoktur.</summary>
    private static readonly IReadOnlyDictionary<Guid, string> NoUserNames = new Dictionary<Guid, string>();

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
            await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(
                session.Id, StorefrontCodes.ActivityKinds.Seen, null, session.VisitorReadDate));
        }

        if (request.After is not { } after)
            return new SendStorefrontChatMessageResponse(await GetRecentMessagesAsync(session.Id, cancellationToken), IsBlocked: session.IsBlocked);

        return new SendStorefrontChatMessageResponse(
            await GetMessagesAfterAsync(session.Id, after, cancellationToken),
            await GetRecentAsync(session.Id, cancellationToken),
            typingTracker.IsOperatorTyping(session.Id),
            session.IsBlocked);
    }

    /// <inheritdoc />
    public async Task NotifyTypingAsync(StorefrontChatTypingRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default)
    {
        var widget = await ResolveWidgetAsync(request.PublicKey, client, cancellationToken);
        var session = await FindActiveSessionAsync(widget.Id, request.SessionToken, DateTime.UtcNow, cancellationToken)
            ?? throw StorefrontErrors.SessionNotFound;

        // Mesajı olmayan sohbet panelde listelenmez
        if (session.IsBlocked || session.LastMessageDate is null)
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
        await clickService.RecordAsync(widget, request, cancellationToken);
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
            .Select(m => new { m.Id, m.CreatedDate })
            .ToListAsync(cancellationToken);

        return new StorefrontRecentMessages(
            recent.Select(m => m.Id).ToList(),
            recent.Count < _options.HistoryLimit ? null : recent[^1].CreatedDate);
    }

    /// <summary>
    /// Anahtarın aktif bir widget'a ait olduğunu ve isteğin izinli bir siteden geldiğini doğrular. Üç durumda da
    /// aynı hata döner; hangi anahtarın var olduğu dışarı sızmaz.
    /// </summary>
    private async Task<StorefrontWidget> ResolveWidgetAsync(string? publicKey, StorefrontClientContext client, CancellationToken cancellationToken)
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

        return widget;
    }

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
        m.IsLiked);

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? null : value.Length <= maxLength ? value : value[..maxLength];
}
