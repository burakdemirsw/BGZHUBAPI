using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public class StorefrontConversationService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontPaymentMethod> paymentMethodRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontChatNotifier notifier) : IStorefrontConversationService
{
    private const int MaxPageSize = 100;
    private const int MaxSearchLength = 100;
    /// <summary>Telefonla aramada en az bu kadar rakam girilmişse rakamlar ayrıca aranır.</summary>
    private const int MinPhoneSearchDigits = 4;
    private const int MaxOperatorMessageLength = 2000;
    /// <summary>Detayda gösterilen son mesaj sayısı.</summary>
    private const int DetailMessageLimit = 500;
    /// <summary>Tarih süzgeci Türkiye günüdür; kayıtlar UTC tutulur.</summary>
    private const string TurkeyTimeZoneId = "Europe/Istanbul";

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

        // Mesajı olmayan oturum (widget açılıp yazılmadan kapatılan) listelenmez.
        var companySessions = sessionRepository.GetWhere(s => s.CompanyId == companyId && s.LastMessageDate != null, tracking: false);

        var counts = new StorefrontConversationCountsResponse(
            await ApplyTab(companySessions, StorefrontConversationTabs.All, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Online, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Waiting, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Unread, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Ordered, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Rated, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Disliked, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Mine, onlineSince, userId).CountAsync(cancellationToken),
            await ApplyTab(companySessions, StorefrontConversationTabs.Archived, onlineSince, userId).CountAsync(cancellationToken));

        var query = ApplySearch(ApplyDates(ApplyTab(companySessions, request.Tab, onlineSince, userId), request.StartDate, request.EndDate), request.Search);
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
            .OrderByDescending(s => s.LastMessageDate)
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

        var items = rows.Select(r => new StorefrontConversationListItemResponse(
                r.Id,
                DisplayName(r.CustomerName, r.VisitorName, r.IsCustomerRecognized),
                r.CustomerPhone ?? VisitorPhone(r.VisitorPhone),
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
                UserName(r.AssignedUserId, assigneeNames)))
            .ToList();

        return new StorefrontConversationListResponse(items, totalCount, counts, ratingAverage);
    }

    private static string? NormalizeTab(string? tab) => tab?.Trim().ToLowerInvariant();

    /// <summary>Sekmenin süzgeci; arşivdeki sohbet yalnız archived sekmesindedir.</summary>
    private IQueryable<StorefrontChatSession> ApplyTab(IQueryable<StorefrontChatSession> query, string? tab, DateTime onlineSince, Guid userId)
    {
        if (NormalizeTab(tab) == StorefrontConversationTabs.Archived)
            return query.Where(s => s.IsArchived);

        query = query.Where(s => !s.IsArchived);
        var orders = orderRepository.GetAll(tracking: false);
        var messages = messageRepository.GetAll(tracking: false);
        return NormalizeTab(tab) switch
        {
            StorefrontConversationTabs.Online => query.Where(s => s.LastSeenDate >= onlineSince),
            StorefrontConversationTabs.Waiting => query.Where(s => s.IsAiPaused && s.LastMessageRoleCode == StorefrontCodes.MessageRoles.Visitor),
            StorefrontConversationTabs.Unread => query.Where(s => s.UnreadCount > 0),
            StorefrontConversationTabs.Ordered => query.Where(s => orders.Any(o => o.SessionId == s.Id && o.StatusCode == StorefrontCodes.OrderStatuses.Sent)),
            StorefrontConversationTabs.Rated => query.Where(s => s.RatingScore != null),
            StorefrontConversationTabs.Disliked => query.Where(s => messages.Any(m => m.SessionId == s.Id && m.IsLiked == false)),
            StorefrontConversationTabs.Mine => query.Where(s => s.AssignedUserId == userId),
            _ => query,
        };
    }

    /// <summary>Son mesaj tarihine göre, Türkiye günü (bitiş günü dahil).</summary>
    private static IQueryable<StorefrontChatSession> ApplyDates(IQueryable<StorefrontChatSession> query, DateTime? startDate, DateTime? endDate)
    {
        if (startDate is { } start)
        {
            var from = TurkeyDayStartUtc(start);
            query = query.Where(s => s.LastMessageDate >= from);
        }
        if (endDate is { } end)
        {
            var to = TurkeyDayStartUtc(end).AddDays(1);
            query = query.Where(s => s.LastMessageDate < to);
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
            messages.Select(m => StorefrontConversationRules.ToMessageResponse(m, userNames)).ToList());
    }

    /// <summary>
    /// Sohbetin müşterisi; sipariş bilgisi girilmediyse yalnız sohbet başında girilen ad soyad ve telefonla döner (yoksa null).
    /// </summary>
    private async Task<StorefrontConversationCustomerResponse?> GetCustomerAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var visitorPhone = VisitorPhone(session.VisitorPhone);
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
            DisplayName($"{customer.FirstName} {customer.LastName}", session.VisitorName, session.IsCustomerRecognized),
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

        if (session.UnreadCount > 0)
        {
            session.UnreadCount = 0;
            session.UpdatedDate = DateTime.UtcNow;
            await sessionRepository.SaveChangesAsync();
            await NotifyStateAsync(session);
        }

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<SendStorefrontConversationMessageResponse> SendMessageAsync(Guid userId, SendStorefrontConversationMessageRequest request, CancellationToken cancellationToken = default)
    {
        var text = request.Text?.Trim() ?? string.Empty;
        if (text.Length == 0)
            throw StorefrontErrors.MessageRequired;
        if (text.Length > MaxOperatorMessageLength)
            throw StorefrontErrors.OperatorMessageTooLong(MaxOperatorMessageLength);

        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);
        var now = DateTime.UtcNow;
        // Süresi dolan oturumun token'ı geçersizdir; ziyaretçi bu mesajı hiç göremez.
        if (session.ExpireDate <= now)
            throw StorefrontErrors.ConversationExpired;

        var message = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Operator,
            Content = text,
            SenderUserId = userId,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(message);

        StorefrontConversationRules.ApplyMessage(session, message);
        // Temsilci cevap yazdıysa sohbeti okumuştur; ilk temsilci mesajı AI'yı durdurur (temsilci devraldı).
        session.UnreadCount = 0;
        if (!session.IsAiPaused)
        {
            session.IsAiPaused = true;
            session.AiPausedByUserId = userId;
            session.AiPausedDate = now;
        }
        session.UpdatedDate = now;
        await messageRepository.SaveChangesAsync();

        var userNames = await referenceRepository.GetUserNamesAsync(
            StateUserIds(session).Append(userId).Distinct().ToList(), cancellationToken);
        var response = StorefrontConversationRules.ToMessageResponse(message, userNames);
        await notifier.NotifyAsync(companyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.Message, response));

        return new SendStorefrontConversationMessageResponse(response, ToState(session, userNames));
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

    /// <summary>Sohbetin durumunda adı görünen kullanıcılar: AI'yı durduran, atanan, atayan, arşivleyen.</summary>
    private static IEnumerable<Guid> StateUserIds(StorefrontChatSession session)
        => new[] { session.AiPausedByUserId, session.AssignedUserId, session.AssignedByUserId, session.ArchivedByUserId }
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
            session.ArchivedDate);

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Panelde görünen ad. Müşteri yalnız telefonuyla tanındıysa ziyaretçinin yazdığı ad önceliklidir: telefon doğrulanmadığı
    /// için temsilci yazana sitedeki üyenin adıyla seslenmez.
    /// </summary>
    private static string? DisplayName(string? customerName, string? visitorName, bool isRecognized)
        => isRecognized
            ? NullIfBlank(visitorName) ?? NullIfBlank(customerName)
            : NullIfBlank(customerName) ?? NullIfBlank(visitorName);

    /// <summary>Sohbet başında girilen telefon (5XXXXXXXXX), müşteri kaydındaki gibi başında 0 ile.</summary>
    private static string? VisitorPhone(string? normalized) => string.IsNullOrEmpty(normalized) ? null : "0" + normalized;
}
