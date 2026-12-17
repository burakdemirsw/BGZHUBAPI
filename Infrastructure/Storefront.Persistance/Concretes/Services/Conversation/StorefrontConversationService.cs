using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public partial class StorefrontConversationService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontPaymentMethod> paymentMethodRepository,
    IStorefrontRepository<StorefrontChatLabel> labelRepository,
    IStorefrontRepository<StorefrontChatSessionLabel> sessionLabelRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontBlockedPhoneService blockedPhoneService,
    IStorefrontChatAttachmentService attachmentService,
    IStorefrontTypingTracker typingTracker,
    IAiCreditService aiCreditService,
    IStorefrontChatNotifier notifier) : IStorefrontConversationService
{
    private const int MaxPageSize = 100;
    private const int MaxSearchLength = 100;
    /// <summary>Telefonla aramada en az bu kadar rakam girilmişse rakamlar ayrıca aranır.</summary>
    private const int MinPhoneSearchDigits = 4;
    /// <summary>Detayda gösterilen son mesaj sayısı.</summary>
    private const int DetailMessageLimit = 500;
    /// <summary>Tarih süzgeci Türkiye günüdür; kayıtlar UTC tutulur.</summary>
    private const string TurkeyTimeZoneId = "Europe/Istanbul";

    /// <summary>Kartlar CardsJson'a camelCase yazılır (StorefrontChatService ile aynı biçim).</summary>
    private static readonly JsonSerializerOptions CardJson = new(JsonSerializerDefaults.Web);

    // ══════════════════════════════════════════════════════════════════════════════
    // Liste
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<StorefrontConversationListResponse> GetListAsync(Guid userId, StorefrontConversationListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var now = DateTime.UtcNow;
        var onlineSince = now.AddSeconds(-StorefrontConversationRules.OnlineWindowSeconds);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);
        // AI kredisi biten şirkette asistan hiçbir sohbete cevap vermez: cevapsız kalan her ziyaretçi temsilciyi bekler.
        var isAiOutOfCredit = !await aiCreditService.HasCreditAsync(companyId, AppCodes.StorefrontAssistant, cancellationToken);

        var companySessions = sessionRepository.GetWhere(s => s.CompanyId == companyId, tracking: false).Where(StorefrontChatSession.IsListed);
        if (request.WidgetId is { } widgetId)
            companySessions = companySessions.Where(s => s.WidgetId == widgetId);

        var counts = new StorefrontConversationCountsResponse(
            await ApplyTab(companySessions, StorefrontConversationTabs.All, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Online, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Waiting, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Unread, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Ordered, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Rated, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Disliked, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Mine, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Archived, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Starred, onlineSince, userId, isAiOutOfCredit).CountAsync(cancellationToken));

        var labelCounts = await GetLabelCountsAsync(companySessions, cancellationToken);

        var tabSessions = ApplyLabel(ApplyTab(companySessions, request.Tab, onlineSince, userId, isAiOutOfCredit), request.LabelId);
        if (request.Ids is { Count: > 0 } ids)
        {
            var pageIds = ids.Take(MaxPageSize).ToList();
            tabSessions = tabSessions.Where(s => pageIds.Contains(s.Id));
        }
        var query = ApplySearch(ApplyDates(tabSessions, request.StartDate, request.EndDate), request.Search);
        var totalCount = await query.CountAsync(cancellationToken);
        var ratingAverage = NormalizeTab(request.Tab) == StorefrontConversationTabs.Rated
            ? await query.AverageAsync(s => (double?)s.RatingScore, cancellationToken)
            : null;

        var customers = customerRepository.GetAll(tracking: false);
        var communications = communicationRepository.GetAll(tracking: false);
        var carts = cartRepository.GetAll(tracking: false);
        var orders = orderRepository.GetAll(tracking: false);
        var messages = messageRepository.GetAll(tracking: false);

        var rows = await query
            .OrderByDescending(s => s.IsPinned)
            .ThenByDescending(s => s.LastMessageDate ?? s.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id,
                s.CreatedDate,
                s.LastMessagePreview,
                s.LastMessageRoleCode,
                s.LastMessageDate,
                s.MessageCount,
                s.UnreadCount,
                s.IsAiPaused,
                s.LastSeenDate,
                s.VisitorReadDate,
                s.Origin,
                CustomerName = customers.Where(c => c.Id == s.CustomerId).Select(c => c.FirstName + " " + c.LastName).FirstOrDefault(),
                CustomerPhone = communications
                    .Where(c => c.CustomerId == s.CustomerId && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile)
                    .Select(c => c.CommAddress)
                    .FirstOrDefault(),
                s.VisitorPhone,
                s.VisitorName,
                s.IsCustomerRecognized,
                s.RatingScore,
                s.AssignedUserId,
                s.IsPinned,
                s.IsMuted,
                s.IsMarkedUnread,
                s.IsBlocked,
                s.OperatorRequestedDate,
                DislikedCount = messages.Count(m => m.SessionId == s.Id && m.IsLiked == false),
                HasOpenCart = carts.Any(c => c.SessionId == s.Id && c.StatusCode == StorefrontCodes.CartStatuses.Open && c.Lines.Any()),
                Order = orders
                    .Where(o => o.SessionId == s.Id)
                    .OrderByDescending(o => o.CreatedDate)
                    .Select(o => new { o.StatusCode, o.ExternalOrderNumber })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var assigneeNames = await referenceRepository.GetUserNamesAsync(
            rows.Where(r => r.AssignedUserId != null).Select(r => r.AssignedUserId!.Value).Distinct().ToList(), cancellationToken);

        var labelIds = await GetLabelIdsAsync(rows.Select(r => r.Id).ToList(), cancellationToken);

        var items = rows.Select(r => new StorefrontConversationListItemResponse(
                r.Id,
                StorefrontConversationRules.DisplayName(r.CustomerName, r.VisitorName, r.IsCustomerRecognized),
                r.CustomerPhone ?? StorefrontConversationRules.VisitorPhone(r.VisitorPhone),
                r.LastMessagePreview,
                r.LastMessageRoleCode is { } role ? StorefrontConversationRules.RoleName(role) : null,
                r.LastMessageDate,
                r.CreatedDate,
                r.MessageCount,
                r.UnreadCount,
                r.IsAiPaused,
                StorefrontConversationRules.IsOnline(r.LastSeenDate, now),
                r.HasOpenCart,
                r.Order is null ? null : StorefrontConversationRules.OrderStatusName(r.Order.StatusCode),
                r.Order?.ExternalOrderNumber,
                r.Origin,
                r.VisitorReadDate,
                r.RatingScore,
                r.DislikedCount,
                UserName(r.AssignedUserId, assigneeNames),
                r.IsPinned,
                r.IsMuted,
                r.IsMarkedUnread,
                r.IsBlocked,
                [.. labelIds[r.Id]],
                r.OperatorRequestedDate))
            .ToList();

        return new StorefrontConversationListResponse(items, totalCount, counts, labelCounts, ratingAverage);
    }

    /// <summary>Etiketlerin sohbet sayısı; arşivdeki sohbet sayılmaz.</summary>
    private async Task<List<StorefrontChatLabelCountResponse>> GetLabelCountsAsync(IQueryable<StorefrontChatSession> companySessions, CancellationToken cancellationToken)
    {
        var sessions = companySessions.Where(s => !s.IsArchived);
        return await sessionLabelRepository.GetAll(tracking: false)
            .Where(l => sessions.Any(s => s.Id == l.SessionId))
            .GroupBy(l => l.LabelId)
            .Select(g => new StorefrontChatLabelCountResponse(g.Key, g.Count()))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Sohbetlerin etiketleri; etiketi olmayan sohbet boş döner.</summary>
    private async Task<ILookup<Guid, Guid>> GetLabelIdsAsync(IReadOnlyCollection<Guid> sessionIds, CancellationToken cancellationToken)
        => (await sessionLabelRepository
                .GetWhere(l => sessionIds.Contains(l.SessionId), tracking: false)
                .Select(l => new { l.SessionId, l.LabelId })
                .ToListAsync(cancellationToken))
            .ToLookup(l => l.SessionId, l => l.LabelId);

    private IQueryable<StorefrontChatSession> ApplyLabel(IQueryable<StorefrontChatSession> query, Guid? labelId)
    {
        if (labelId is not { } id)
            return query;

        var labels = sessionLabelRepository.GetAll(tracking: false);
        return query.Where(s => labels.Any(l => l.SessionId == s.Id && l.LabelId == id));
    }

    private static string? NormalizeTab(string? tab) => tab?.Trim().ToLowerInvariant();

    /// <summary>Sekmenin süzgeci; arşivdeki sohbet yalnız archived sekmesindedir.</summary>
    private IQueryable<StorefrontChatSession> ApplyTab(IQueryable<StorefrontChatSession> query, string? tab, DateTime onlineSince, Guid userId, bool isAiOutOfCredit)
    {
        if (NormalizeTab(tab) == StorefrontConversationTabs.Archived)
            return query.Where(s => s.IsArchived);

        query = query.Where(s => !s.IsArchived);
        var orders = orderRepository.GetAll(tracking: false);
        var messages = messageRepository.GetAll(tracking: false);
        return NormalizeTab(tab) switch
        {
            StorefrontConversationTabs.Online => query.Where(s => s.LastSeenDate >= onlineSince),
            StorefrontConversationTabs.Waiting => query.Where(s => s.OperatorRequestedDate != null
                || ((s.IsAiPaused || isAiOutOfCredit) && s.LastMessageRoleCode == StorefrontCodes.MessageRoles.Visitor)),
            StorefrontConversationTabs.Unread => query.Where(s => s.UnreadCount > 0 || s.IsMarkedUnread),
            StorefrontConversationTabs.Ordered => query.Where(s => orders.Any(o => o.SessionId == s.Id && o.StatusCode == StorefrontCodes.OrderStatuses.Sent)),
            StorefrontConversationTabs.Rated => query.Where(s => s.RatingScore != null),
            StorefrontConversationTabs.Disliked => query.Where(s => messages.Any(m => m.SessionId == s.Id && m.IsLiked == false)),
            StorefrontConversationTabs.Starred => query.Where(s => messages.Any(m => m.SessionId == s.Id && m.IsStarred)),
            StorefrontConversationTabs.Mine => query.Where(s => s.AssignedUserId == userId),
            _ => query,
        };
    }

    /// <summary>Son mesaj tarihine göre, Türkiye günü (bitiş günü dahil); telefonunu bırakıp yazmayanda sohbetin açıldığı tarih.</summary>
    private static IQueryable<StorefrontChatSession> ApplyDates(IQueryable<StorefrontChatSession> query, DateTime? startDate, DateTime? endDate)
    {
        if (startDate is { } start)
        {
            var from = TurkeyDayStartUtc(start);
            query = query.Where(s => (s.LastMessageDate ?? s.CreatedDate) >= from);
        }
        if (endDate is { } end)
        {
            var to = TurkeyDayStartUtc(end).AddDays(1);
            query = query.Where(s => (s.LastMessageDate ?? s.CreatedDate) < to);
        }
        return query;
    }

    private static DateTime TurkeyDayStartUtc(DateTime day)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day.Date, DateTimeKind.Unspecified), TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId));

    /// <summary>Müşteri adı, telefon / e-posta, sipariş no ve mesaj metninde arar.</summary>
    private IQueryable<StorefrontChatSession> ApplySearch(IQueryable<StorefrontChatSession> query, string? search)
    {
        var term = search?.Trim();
        if (string.IsNullOrEmpty(term))
            return query;
        if (term.Length > MaxSearchLength)
            term = term[..MaxSearchLength];

        // "0532 123 45 67" gibi yazılan telefon, kayıtlı numaranın rakamlarıyla da eşleşsin.
        var digits = new string(term.Where(char.IsDigit).ToArray()).TrimStart('0');
        var hasDigits = digits.Length >= MinPhoneSearchDigits;

        var customers = customerRepository.GetAll(tracking: false);
        var communications = communicationRepository.GetAll(tracking: false);
        var orders = orderRepository.GetAll(tracking: false);
        var messages = messageRepository.GetAll(tracking: false);

        return query.Where(s =>
            customers.Any(c => c.Id == s.CustomerId && (c.FirstName + " " + c.LastName).Contains(term))
            || communications.Any(c => c.CustomerId == s.CustomerId
                && (c.CommAddress.Contains(term) || (hasDigits && c.NormalizedAddress.Contains(digits))))
            || (hasDigits && s.VisitorPhone != null && s.VisitorPhone.Contains(digits))
            || (s.VisitorName != null && s.VisitorName.Contains(term))
            || orders.Any(o => o.SessionId == s.Id && o.ExternalOrderNumber != null && o.ExternalOrderNumber.Contains(term))
            || messages.Any(m => m.SessionId == s.Id && m.Content.Contains(term)));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Detay
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<StorefrontConversationDetailResponse> GetDetailAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: false, cancellationToken);
        var now = DateTime.UtcNow;

        var messages = await messageRepository
            .GetWhere(m => m.SessionId == session.Id, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(DetailMessageLimit)
            .ToListAsync(cancellationToken);
        messages.Reverse();

        var userIds = messages.Where(m => m.SenderUserId != null).Select(m => m.SenderUserId!.Value).ToHashSet();
        userIds.UnionWith(StateUserIds(session));
        var userNames = await referenceRepository.GetUserNamesAsync(userIds, cancellationToken);
        var quotes = await StorefrontMessageQuotes.LoadAsync(messageRepository, session.Id, messages, cancellationToken);
        var labelIds = await GetLabelIdsAsync([session.Id], cancellationToken);

        return new StorefrontConversationDetailResponse(
            session.Id,
            session.CreatedDate,
            session.LastSeenDate,
            session.VisitorReadDate,
            StorefrontConversationRules.IsOnline(session.LastSeenDate, now),
            session.ExpireDate <= now,
            session.Origin,
            ToState(session, userNames),
            await GetCustomerAsync(session, cancellationToken),
            await GetOpenCartAsync(session.Id, cancellationToken),
            await GetOrdersAsync(session.Id, cancellationToken),
            session.RatingScore is { } score
                ? new StorefrontConversationRatingResponse(score, session.RatingComment, session.RatedDate ?? session.UpdatedDate)
                : null,
            [.. labelIds[session.Id]],
            messages.Select(m => StorefrontConversationRules.ToMessageResponse(m, userNames, StorefrontMessageQuotes.Find(m, quotes))).ToList(),
            OperatorMessageFooter: await GetOperatorFooterAsync(session.Id, cancellationToken));
    }

    /// <summary>Temsilcinin mesajına gönderilirken eklenen mesaj sonu metni (StorefrontMessageFooterRules); mağaza açmadıysa null.</summary>
    private Task<string?> GetOperatorFooterAsync(Guid sessionId, CancellationToken cancellationToken)
        => sessionRepository
            .GetWhere(s => s.Id == sessionId, tracking: false)
            .Select(s => s.Widget!.AddFooterToOperatorMessages ? s.Widget.MessageFooter : null)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Sohbetin müşterisi; sipariş bilgisi girilmediyse yalnız sohbet başında girilen ad soyad ve telefonla döner (yoksa null).
    /// </summary>
    private async Task<StorefrontConversationCustomerResponse?> GetCustomerAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var visitorPhone = StorefrontConversationRules.VisitorPhone(session.VisitorPhone);
        var visitorOnly = visitorPhone is null ? null : new StorefrontConversationCustomerResponse(session.VisitorName, visitorPhone, null, false);
        if (session.CustomerId is not { } customerId)
            return visitorOnly;

        var customer = await customerRepository
            .GetWhere(c => c.Id == customerId, tracking: false)
            .Select(c => new { c.FirstName, c.LastName })
            .FirstOrDefaultAsync(cancellationToken);
        if (customer is null)
            return visitorOnly;

        var contacts = await communicationRepository
            .GetWhere(c => c.CustomerId == customerId, tracking: false)
            .Select(c => new { c.CommunicationTypeCode, c.CommAddress })
            .ToListAsync(cancellationToken);

        return new StorefrontConversationCustomerResponse(
            StorefrontConversationRules.DisplayName($"{customer.FirstName} {customer.LastName}", session.VisitorName, session.IsCustomerRecognized),
            contacts.FirstOrDefault(c => c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile)?.CommAddress,
            contacts.FirstOrDefault(c => c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Email)?.CommAddress,
            !string.IsNullOrEmpty(session.VerifiedPhone));
    }

    private async Task<StorefrontConversationCartResponse?> GetOpenCartAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var cart = await cartRepository
            .GetWhere(c => c.SessionId == sessionId && c.StatusCode == StorefrontCodes.CartStatuses.Open, tracking: false)
            .Select(c => new
            {
                c.CurrencyCode,
                Lines = c.Lines
                    .OrderBy(l => l.CreatedDate)
                    .Select(l => new StorefrontConversationCartLineResponse(
                        l.ProductName, l.VariantDescription, l.ImageUrl, l.ProductUrl, l.Quantity, l.UnitPrice, l.UnitPrice * l.Quantity))
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (cart is null || cart.Lines.Count == 0)
            return null;

        return new StorefrontConversationCartResponse(cart.Lines, cart.Lines.Sum(l => l.Quantity), cart.Lines.Sum(l => l.LineTotal), cart.CurrencyCode);
    }

    private async Task<List<StorefrontConversationOrderResponse>> GetOrdersAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var paymentMethods = paymentMethodRepository.GetAll(tracking: false);
        var orders = await orderRepository
            .GetWhere(o => o.SessionId == sessionId, tracking: false)
            .OrderByDescending(o => o.CreatedDate)
            .Select(o => new
            {
                o.StatusCode,
                o.ExternalOrderNumber,
                o.GrandTotal,
                o.CurrencyCode,
                PaymentMethodName = paymentMethods.Where(p => p.Code == o.PaymentMethodCode).Select(p => p.Description).FirstOrDefault(),
                o.ErrorMessage,
                o.CreatedDate,
            })
            .ToListAsync(cancellationToken);

        return orders.Select(o => new StorefrontConversationOrderResponse(
                StorefrontConversationRules.OrderStatusName(o.StatusCode),
                o.ExternalOrderNumber,
                o.GrandTotal,
                o.CurrencyCode,
                o.PaymentMethodName,
                o.ErrorMessage,
                o.CreatedDate))
            .ToList();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // İşlemler
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<StorefrontConversationStateResponse> MarkReadAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);

        if (session.UnreadCount > 0 || session.IsMarkedUnread)
        {
            session.UnreadCount = 0;
            session.IsMarkedUnread = false;
            session.UpdatedDate = DateTime.UtcNow;
            await sessionRepository.SaveChangesAsync();
            await NotifyStateAsync(session);
        }

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }

    /// <inheritdoc />
    public Task<SendStorefrontConversationMessageResponse> SendMessageAsync(Guid userId, SendStorefrontConversationMessageRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            throw StorefrontErrors.MessageRequired;
        return AddOperatorMessageAsync(userId, request, file: null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<SendStorefrontConversationMessageResponse> SendFileAsync(Guid userId, SendStorefrontConversationMessageRequest request, StorefrontAttachmentFile file, CancellationToken cancellationToken = default)
        => AddOperatorMessageAsync(userId, request, file, cancellationToken);

    /// <inheritdoc />
    public Task<SendStorefrontConversationMessageResponse> SendCardsAsync(
        Guid userId, SendStorefrontConversationMessageRequest request, IReadOnlyList<StorefrontChatCard> cards, bool isForwarded, CancellationToken cancellationToken = default)
        => AddOperatorMessageAsync(userId, request, file: null, cancellationToken, cards, isForwarded);

    private async Task<SendStorefrontConversationMessageResponse> AddOperatorMessageAsync(
        Guid userId, SendStorefrontConversationMessageRequest request, StorefrontAttachmentFile? file, CancellationToken cancellationToken,
        IReadOnlyList<StorefrontChatCard>? readyCards = null, bool isForwarded = false)
    {
        var text = StorefrontConversationRules.ReadOperatorText(request.Text);

        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);

        // Cevabı alınamayan istek aynı kimlikle yeniden gönderilir; mesaj yazılmışsa ikinci kez yazılmaz.
        if (await FindSentMessageAsync(session.Id, request.ClientMessageId, cancellationToken) is { } sent)
            return await ToSendResponseAsync(session, sent, cancellationToken);

        StorefrontConversationRules.EnsureWritable(session);
        if (request.ReplyToMessageId is { } replyToId
            && !await messageRepository.GetWhere(m => m.Id == replyToId && m.SessionId == session.Id, tracking: false).AnyAsync(cancellationToken))
            throw StorefrontErrors.ReplyMessageNotFound;

        IReadOnlyList<StorefrontChatCard> cards = file is null
            ? readyCards ?? []
            : [await attachmentService.StoreAsync(companyId, session.Id, file, cancellationToken)];

        var footer = await GetOperatorFooterAsync(session.Id, cancellationToken);

        // Tarih dosya yüklendikten sonra alınır; widget yalnız son gördüğünden yeni tarihli mesajları ister.
        var now = DateTime.UtcNow;
        var message = new StorefrontChatMessage
        {
            Id = request.ClientMessageId is { } clientId && clientId != Guid.Empty ? clientId : Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Operator,
            Content = StorefrontMessageFooterRules.Append(text, footer),
            CardsJson = cards.Count == 0 ? null : JsonSerializer.Serialize(cards, CardJson),
            SenderUserId = userId,
            ReplyToMessageId = request.ReplyToMessageId,
            IsForwarded = isForwarded,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(message);

        StorefrontConversationRules.ApplyMessage(session, message);
        // Temsilci cevap yazdıysa sohbeti okumuştur; ilk temsilci mesajı AI'yı durdurur (temsilci devraldı).
        session.UnreadCount = 0;
        session.IsMarkedUnread = false;
        StorefrontConversationRules.CloseOperatorRequest(session);
        if (!session.IsAiPaused)
        {
            session.IsAiPaused = true;
            session.AiPausedByUserId = userId;
            session.AiPausedDate = now;
        }
        session.UpdatedDate = now;
        await messageRepository.SaveChangesAsync();
        typingTracker.ClearOperatorTyping(session.Id);

        var response = await ToSendResponseAsync(session, message, cancellationToken);
        await notifier.NotifyAsync(companyId, new StorefrontChatActivityNotification(
            session.Id, StorefrontCodes.ActivityKinds.Message, response.Message, IsMuted: session.IsMuted));
        return response;
    }

    private async Task<StorefrontChatMessage?> FindSentMessageAsync(Guid sessionId, Guid? clientMessageId, CancellationToken cancellationToken)
        => clientMessageId is not { } id || id == Guid.Empty
            ? null
            : await messageRepository
                .GetWhere(m => m.Id == id && m.SessionId == sessionId && m.RoleCode == StorefrontCodes.MessageRoles.Operator, tracking: false)
                .FirstOrDefaultAsync(cancellationToken);

    private async Task<SendStorefrontConversationMessageResponse> ToSendResponseAsync(StorefrontChatSession session, StorefrontChatMessage message, CancellationToken cancellationToken)
    {
        var userIds = StateUserIds(session).ToHashSet();
        if (message.SenderUserId is { } senderId)
            userIds.Add(senderId);
        var userNames = await referenceRepository.GetUserNamesAsync(userIds, cancellationToken);
        var quotes = await StorefrontMessageQuotes.LoadAsync(messageRepository, session.Id, [message], cancellationToken);
        return new SendStorefrontConversationMessageResponse(
            StorefrontConversationRules.ToMessageResponse(message, userNames, StorefrontMessageQuotes.Find(message, quotes)),
            ToState(session, userNames));
    }

    /// <inheritdoc />
    public async Task<StorefrontConversationStateResponse> DeleteMessageAsync(Guid userId, DeleteStorefrontConversationMessageRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);
        var message = await messageRepository
            .GetWhere(m => m.Id == request.MessageId && m.SessionId == session.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.ConversationMessageNotFound;

        if (await IsUnreadAsync(session, message, cancellationToken))
            session.UnreadCount--;

        // Listedeki özet silinen mesajı göstermesin; "cevap bekleyen" sekmesi de son mesajı yazana bakar. Göndereni olmayan
        // temsilci mesajı (mesai dışı bilgisi) özete sayılmaz.
        var lastMessage = await messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.Id != message.Id
                && (m.RoleCode != StorefrontCodes.MessageRoles.Operator || m.SenderUserId != null), tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
        StorefrontConversationRules.SetLastMessage(session, lastMessage);
        session.UpdatedDate = DateTime.UtcNow;

        messageRepository.Remove(message);
        await messageRepository.SaveChangesAsync();
        // Açık diğer paneller sohbeti yeniden okur; ziyaretçinin penceresi silineni yoklarken öğrenir (StorefrontRecentMessages).
        await NotifyStateAsync(session);

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }

    /// <summary>Okunmamış sayısı son ziyaretçi mesajlarını sayar; mesaj onlardan biri mi?</summary>
    private async Task<bool> IsUnreadAsync(StorefrontChatSession session, StorefrontChatMessage message, CancellationToken cancellationToken)
    {
        if (session.UnreadCount == 0 || message.RoleCode != StorefrontCodes.MessageRoles.Visitor)
            return false;

        var newerCount = await messageRepository
            .GetWhere(m => m.SessionId == session.Id && m.RoleCode == StorefrontCodes.MessageRoles.Visitor
                && m.CreatedDate > message.CreatedDate, tracking: false)
            .CountAsync(cancellationToken);
        return newerCount < session.UnreadCount;
    }

    /// <inheritdoc />
    public async Task<StorefrontConversationStateResponse> SetAiPausedAsync(Guid userId, SetStorefrontConversationAiRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);

        if (session.IsAiPaused != request.IsAiPaused)
        {
            var now = DateTime.UtcNow;
            session.IsAiPaused = request.IsAiPaused;
            session.AiPausedByUserId = request.IsAiPaused ? userId : null;
            session.AiPausedDate = request.IsAiPaused ? now : null;
            session.UpdatedDate = now;
            await sessionRepository.SaveChangesAsync();
            await NotifyStateAsync(session);
        }

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<List<StorefrontAssigneeResponse>> GetAssigneesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        return await referenceRepository.GetAssigneesAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontConversationStateResponse> AssignAsync(Guid userId, AssignStorefrontConversationRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);

        if (session.AssignedUserId != request.AssigneeId)
        {
            if (request.AssigneeId is { } assigneeId
                && (await referenceRepository.GetAssigneesAsync(companyId, cancellationToken)).All(a => a.Id != assigneeId))
                throw StorefrontErrors.AssigneeInvalid;

            var now = DateTime.UtcNow;
            session.AssignedUserId = request.AssigneeId;
            session.AssignedByUserId = request.AssigneeId is null ? null : userId;
            session.AssignedDate = request.AssigneeId is null ? null : now;
            session.UpdatedDate = now;
            await sessionRepository.SaveChangesAsync();
            await NotifyStateAsync(session);
        }

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<StorefrontConversationStateResponse> SetArchivedAsync(Guid userId, SetStorefrontConversationArchivedRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);

        if (session.IsArchived != request.IsArchived)
        {
            var now = DateTime.UtcNow;
            StorefrontConversationRules.SetArchived(session, request.IsArchived ? userId : null, now);
            session.UpdatedDate = now;
            await sessionRepository.SaveChangesAsync();
            await NotifyStateAsync(session);
        }

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }

    /// <inheritdoc />
    public Task<Guid?> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken);

    // ══════════════════════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════════════════════

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    /// <summary>Sohbet yalnız kullanıcının şirketindeyse bulunur; başka şirketin sohbeti "bulunamadı" sayılır.</summary>
    private async Task<StorefrontChatSession> FindSessionAsync(Guid companyId, Guid sessionId, bool tracking, CancellationToken cancellationToken)
        => await sessionRepository
            .GetWhere(s => s.Id == sessionId && s.CompanyId == companyId, tracking)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.ConversationNotFound;

    /// <summary>Sohbetin durumunda adı görünen kullanıcılar: AI'yı durduran, atanan, atayan, arşivleyen, engelleyen.</summary>
    private static IEnumerable<Guid> StateUserIds(StorefrontChatSession session)
        => new[] { session.AiPausedByUserId, session.AssignedUserId, session.AssignedByUserId, session.ArchivedByUserId, session.BlockedByUserId }
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct();

    private async Task<IReadOnlyDictionary<Guid, string>> GetStateUserNamesAsync(StorefrontChatSession session, CancellationToken cancellationToken)
        => await referenceRepository.GetUserNamesAsync(StateUserIds(session).ToList(), cancellationToken);

    private static string? UserName(Guid? userId, IReadOnlyDictionary<Guid, string> userNames)
        => userId is { } id && userNames.TryGetValue(id, out var name) ? name : null;

    private Task NotifyStateAsync(StorefrontChatSession session)
        => notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));

    private static StorefrontConversationStateResponse ToState(StorefrontChatSession session, IReadOnlyDictionary<Guid, string> userNames)
        => new(
            session.Id,
            session.IsAiPaused,
            UserName(session.AiPausedByUserId, userNames),
            session.AiPausedDate,
            session.UnreadCount,
            session.AssignedUserId,
            UserName(session.AssignedUserId, userNames),
            UserName(session.AssignedByUserId, userNames),
            session.AssignedDate,
            session.IsArchived,
            UserName(session.ArchivedByUserId, userNames),
            session.ArchivedDate,
            session.IsPinned,
            session.IsMuted,
            session.IsMarkedUnread,
            session.IsBlocked,
            UserName(session.BlockedByUserId, userNames),
            session.BlockedDate,
            session.OperatorRequestedDate,
            session.OperatorRequestedDate is null ? null : session.OperatorRequestReason);
}
