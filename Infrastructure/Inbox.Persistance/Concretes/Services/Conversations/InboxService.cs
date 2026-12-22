using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.CannedAnswer;
using Application.Services;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Inbox.Domain.Entities;
using Inbox.Domain.Exceptions;
using Inbox.Persistance.Concretes.Services.Common;
using Inbox.Persistance.Concretes.Services.Projection;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Services.Conversations;

/// <inheritdoc />
public sealed class InboxService(
    InboxAccessService accessService,
    IInboxRepository<InboxChannel> channelRepository,
    IInboxRepository<InboxConversation> conversationRepository,
    IInboxRepository<InboxMessage> messageRepository,
    IInboxReferenceRepository referenceRepository,
    ICannedAnswerService cannedAnswerService,
    IInboxProjector projector,
    IInboxNotifier notifier) : IInboxService
{
    private const int MaxPageSize = 100;
    private const int MaxSearchLength = 100;
    /// <summary>Telefonla aramada en az bu kadar rakam girilmişse rakamlar ayrıca aranır.</summary>
    private const int MinPhoneSearchDigits = 4;
    /// <summary>Detayda gösterilen son mesaj sayısı.</summary>
    private const int DetailMessageLimit = 500;
    private const int RelatedLimit = 10;

    // ══════════════════════════════════════════════════════════════════════════════
    // Liste
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<List<InboxChannelResponse>> GetChannelsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var access = await accessService.GetAsync(userId, cancellationToken);
        var now = DateTime.UtcNow;

        var channels = await channelRepository
            .GetWhere(c => c.CompanyId == access.CompanyId && access.SourceCodes.Contains(c.SourceCode), tracking: false)
            .OrderBy(c => c.ChannelCode).ThenBy(c => c.DisplayName)
            .ToListAsync(cancellationToken);

        var visible = Visible(access).WhereListed();
        var waiting = await CountByChannelAsync(visible.WhereWaiting(now), cancellationToken);
        var unread = await CountByChannelAsync(visible.WhereUnread(), cancellationToken);
        var platforms = await referenceRepository.GetPlatformsAsync(
            channels.Where(c => c.CompanyExtensionId != null).Select(c => c.CompanyExtensionId!.Value).Distinct().ToList(), cancellationToken);

        return channels
            .Select(c =>
            {
                var adapter = access.AdapterOf(c.SourceCode);
                return new InboxChannelResponse(
                    c.Id, c.ChannelCode, c.DisplayName, InboxCodes.ConversationTypes.NameOf(adapter.ConversationTypeCode), c.ExternalAccountId,
                    c.CompanyExtensionId is { } extensionId ? platforms.GetValueOrDefault(extensionId) : null,
                    adapter.Icon, c.IsActive,
                    waiting.GetValueOrDefault(c.Id), unread.GetValueOrDefault(c.Id), adapter.GetCapabilities(c.ChannelCode));
            })
            .ToList();
    }

    private static Task<Dictionary<Guid, int>> CountByChannelAsync(IQueryable<InboxConversation> query, CancellationToken cancellationToken)
        => query
            .GroupBy(c => c.ChannelId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

    /// <inheritdoc />
    public async Task<InboxConversationListResponse> GetListAsync(Guid userId, InboxConversationListRequest request, CancellationToken cancellationToken = default)
    {
        var access = await accessService.GetAsync(userId, cancellationToken);
        var now = DateTime.UtcNow;
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);

        var conversations = Visible(access);
        if (request.ChannelId is { } channelId)
            conversations = conversations.Where(c => c.ChannelId == channelId);
        if (InboxCodes.ConversationTypes.CodeOf(request.Type) is { } typeCode)
            conversations = conversations.Where(c => c.TypeCode == typeCode);

        // Gizlenenler yalnız yöneticiye açıktır; gizlenen yoksa role bakılmaz.
        var hiddenCount = await conversations.WhereView(InboxViews.Hidden, userId, now).CountAsync(cancellationToken);
        if (hiddenCount > 0 && !await accessService.CanManageHiddenAsync(userId, cancellationToken))
            hiddenCount = 0;

        var counts = new InboxViewCountsResponse(
            await conversations.WhereView(InboxViews.All, userId, now).CountAsync(cancellationToken),
            await conversations.WhereView(InboxViews.Waiting, userId, now).CountAsync(cancellationToken),
            await conversations.WhereView(InboxViews.Urgent, userId, now).CountAsync(cancellationToken),
            await conversations.WhereView(InboxViews.Unread, userId, now).CountAsync(cancellationToken),
            await conversations.WhereView(InboxViews.Mine, userId, now).CountAsync(cancellationToken),
            await conversations.WhereView(InboxViews.Archived, userId, now).CountAsync(cancellationToken),
            hiddenCount);

        if (hiddenCount == 0 && InboxQueries.IsHiddenView(request.View))
            return new InboxConversationListResponse([], 0, counts);

        var query = ApplySearch(conversations.WhereView(request.View, userId, now).WhereDates(request.StartDate, request.EndDate), request.Search);
        var totalCount = await query.CountAsync(cancellationToken);

        // Acil görünümünde süresi en yakın olan, diğerlerinde son yazılan başta durur.
        var ordered = string.Equals(request.View?.Trim(), InboxViews.Urgent, StringComparison.OrdinalIgnoreCase)
            ? query.OrderBy(c => c.UrgentDate)
            : query.OrderByDescending(c => c.IsPinned).ThenByDescending(c => c.LastMessageDate);
        var rows = await ordered
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var userNames = await referenceRepository.GetUserNamesAsync(AssigneeIds(rows), cancellationToken);
        return new InboxConversationListResponse(rows.Select(c => ToListItem(c, userNames, now)).ToList(), totalCount, counts);
    }

    /// <summary>Şirketin, kullanıcının görebildiği kanallardaki konuşmaları.</summary>
    private IQueryable<InboxConversation> Visible(InboxAccess access, bool tracking = false)
        => conversationRepository.GetAll(tracking).WhereVisible(access);

    private IQueryable<InboxConversation> ApplySearch(IQueryable<InboxConversation> query, string? search)
    {
        var term = search?.Trim();
        if (string.IsNullOrEmpty(term))
            return query;
        if (term.Length > MaxSearchLength)
            term = term[..MaxSearchLength];

        // "0532 123 45 67" gibi yazılan telefon, kayıtlı numaranın rakamlarıyla da eşleşsin.
        var digits = new string(term.Where(char.IsDigit).ToArray()).TrimStart('0');
        var hasDigits = digits.Length >= MinPhoneSearchDigits;
        var messages = messageRepository.GetAll(tracking: false);

        return query.Where(c =>
            (c.ContactName != null && c.ContactName.Contains(term))
            || (hasDigits && c.ContactPhone != null && c.ContactPhone.Contains(digits))
            || (c.SubjectTitle != null && c.SubjectTitle.Contains(term))
            || c.ExternalThreadId == term
            || messages.Any(m => m.ConversationId == c.Id && m.Content.Contains(term)));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Detay
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<InboxConversationDetailResponse> GetDetailAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var access = await accessService.GetAsync(userId, cancellationToken);
        var conversation = await FindAsync(access, request.Id, cancellationToken);
        return await BuildDetailAsync(access, conversation, cancellationToken);
    }

    private async Task<InboxConversationDetailResponse> BuildDetailAsync(InboxAccess access, InboxConversation conversation, CancellationToken cancellationToken)
    {
        var messages = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id, tracking: false)
            .OrderByDescending(m => m.SentDate).ThenByDescending(m => m.CreatedDate)
            .Take(DetailMessageLimit)
            .ToListAsync(cancellationToken);
        messages.Reverse();

        var userIds = messages.Where(m => m.SenderUserId != null).Select(m => m.SenderUserId!.Value)
            .Concat(AssigneeIds([conversation]))
            .ToHashSet();
        var userNames = await referenceRepository.GetUserNamesAsync(userIds, cancellationToken);
        var messagesById = messages.ToDictionary(m => m.Id);
        var adapter = access.AdapterOf(conversation.Channel!.SourceCode);

        return new InboxConversationDetailResponse(
            ToListItem(conversation, userNames, DateTime.UtcNow),
            conversation.CreatedDate,
            conversation.ContactReadDate,
            await adapter.GetContextAsync(access.UserId, conversation.Id, cancellationToken),
            messages.Select(m => ToMessage(m, userNames, messagesById)).ToList(),
            await GetRelatedAsync(access, conversation, cancellationToken),
            adapter.GetCapabilities(conversation.Channel.ChannelCode).CanHide && await accessService.CanManageHiddenAsync(access.UserId, cancellationToken));
    }

    private async Task<IReadOnlyList<InboxRelatedConversationResponse>> GetRelatedAsync(InboxAccess access, InboxConversation conversation, CancellationToken cancellationToken)
    {
        if (conversation.ContactId is not { } contactId)
            return [];

        var rows = await Visible(access)
            .Where(c => c.ContactId == contactId && c.Id != conversation.Id && !c.IsHidden)
            .OrderByDescending(c => c.LastMessageDate)
            .Take(RelatedLimit)
            .ToListAsync(cancellationToken);
        return rows
            .Select(c => new InboxRelatedConversationResponse(
                c.Id, c.ChannelId, InboxCodes.ConversationTypes.NameOf(c.TypeCode), InboxCodes.ConversationStatuses.NameOf(c.StatusCode),
                c.LastMessagePreview, c.SubjectTitle, c.LastMessageDate))
            .ToList();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // İşlemler
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<InboxConversationDetailResponse> SendAsync(Guid userId, SendInboxMessageRequest request, InboxOutgoingFile? file = null, CancellationToken cancellationToken = default)
    {
        var (access, conversation, adapter) = await OpenAsync(userId, request.Id, cancellationToken);
        var capabilities = adapter.GetCapabilities(conversation.Channel!.ChannelCode);
        var text = request.Text?.Trim() ?? string.Empty;

        if (file is null && text.Length == 0)
            throw InboxErrors.MessageRequired;
        if ((file is null && text.Length < capabilities.MinLength) || text.Length > capabilities.MaxLength)
            throw InboxErrors.MessageLengthInvalid(capabilities.MinLength, capabilities.MaxLength);
        if ((file is not null && !capabilities.CanSendFiles) || (request.ReplyToMessageId is not null && !capabilities.CanQuote))
            throw InboxErrors.NotSupported(conversation.Channel.DisplayName);

        try
        {
            await adapter.SendAsync(userId, conversation.Id, new InboxOutgoingMessage(text, request.ReplyToMessageId, request.ClientMessageId, file), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Cevap gitmese de kaynak değişmiş olabilir (soru bu arada pazaryerinden cevaplanmış); ekran güncel hâlini görsün.
            await ProjectAndNotifyAsync(conversation, cancellationToken);
            throw;
        }

        await ProjectAndNotifyAsync(conversation, cancellationToken);
        return await BuildDetailAsync(access, await FindAsync(access, request.Id, cancellationToken), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InboxConversationDetailResponse> DeleteMessageAsync(Guid userId, DeleteInboxMessageRequest request, CancellationToken cancellationToken = default)
    {
        var (access, conversation, adapter) = await OpenAsync(userId, request.Id, cancellationToken);
        if (!adapter.GetCapabilities(conversation.Channel!.ChannelCode).CanDeleteMessages)
            throw InboxErrors.NotSupported(conversation.Channel.DisplayName);

        await adapter.DeleteMessageAsync(userId, conversation.Id, request.MessageId, cancellationToken);
        await ProjectAndNotifyAsync(conversation, cancellationToken);
        return await BuildDetailAsync(access, await FindAsync(access, request.Id, cancellationToken), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InboxConversationListItemResponse> ChangeStateAsync(Guid userId, Guid conversationId, InboxStateChange change, CancellationToken cancellationToken = default)
    {
        var (access, conversation, adapter) = await OpenAsync(userId, conversationId, cancellationToken);

        if (change.Kind == InboxStateChangeKind.AiPause && !adapter.GetCapabilities(conversation.Channel!.ChannelCode).CanPauseAi)
            throw InboxErrors.NotSupported(conversation.Channel.DisplayName);
        if (change.Kind == InboxStateChangeKind.Hide)
        {
            if (!adapter.GetCapabilities(conversation.Channel!.ChannelCode).CanHide)
                throw InboxErrors.NotSupported(conversation.Channel.DisplayName);
            if (!await accessService.CanManageHiddenAsync(userId, cancellationToken))
                throw InboxErrors.HideAccessDenied;
        }
        if (change is { Kind: InboxStateChangeKind.Assign, AssigneeId: { } assigneeId }
            && (await referenceRepository.GetAssigneesAsync(access.CompanyId, cancellationToken)).All(a => a.Id != assigneeId))
            throw InboxErrors.AssigneeInvalid;

        if (await adapter.ChangeStateAsync(userId, conversationId, change, cancellationToken))
            await ProjectAndNotifyAsync(conversation, cancellationToken);
        else
            await ApplyOwnStateAsync(access, conversationId, change, cancellationToken);

        var updated = await FindAsync(access, conversationId, cancellationToken);
        return ToListItem(updated, await referenceRepository.GetUserNamesAsync(AssigneeIds([updated]), cancellationToken), DateTime.UtcNow);
    }

    /// <summary>Kaynağın tutmadığı panel durumu Mesaj Merkezi'nin satırına yazılır.</summary>
    private async Task ApplyOwnStateAsync(InboxAccess access, Guid conversationId, InboxStateChange change, CancellationToken cancellationToken)
    {
        var row = await Visible(access, tracking: true).FirstAsync(c => c.Id == conversationId, cancellationToken);
        switch (change.Kind)
        {
            case InboxStateChangeKind.Read:
                // Her açılışta çağrılır; okunmamışı yoksa yazılmaz ve bildirilmez.
                if (row.UnreadCount == 0 && !row.IsMarkedUnread)
                    return;
                row.UnreadCount = 0;
                row.IsMarkedUnread = false;
                break;
            case InboxStateChangeKind.Unread:
                row.IsMarkedUnread = true;
                break;
            case InboxStateChangeKind.Assign:
                row.AssignedUserId = change.AssigneeId;
                break;
            case InboxStateChangeKind.Archive:
                row.IsArchived = change.Value;
                break;
            case InboxStateChangeKind.Pin:
                row.IsPinned = change.Value;
                break;
            case InboxStateChangeKind.AiPause:
                // Durumu kendisi tutmayan kanalın AI'sı (Instagram'da Sosyal Medya AI Asistanı) buradan okur.
                row.IsAiPaused = change.Value;
                break;
            case InboxStateChangeKind.Hide:
                row.IsHidden = change.Value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change), change.Kind, "Desteklenmeyen durum değişikliği.");
        }

        row.UpdatedDate = DateTime.UtcNow;
        await conversationRepository.SaveChangesAsync();
        await notifier.NotifyAsync(access.CompanyId, new InboxActivityNotification(
            conversationId, InboxCodes.ActivityKinds.State, Type: InboxCodes.ConversationTypes.NameOf(row.TypeCode)));
    }

    /// <inheritdoc />
    public async Task<InboxDraftResponse> CreateDraftAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var (_, conversation, adapter) = await OpenAsync(userId, request.Id, cancellationToken);
        if (!adapter.GetCapabilities(conversation.Channel!.ChannelCode).CanDraftWithAi)
            throw InboxErrors.NotSupported(conversation.Channel.DisplayName);
        return await adapter.CreateDraftAsync(userId, conversation.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task NotifyTypingAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var (_, conversation, adapter) = await OpenAsync(userId, request.Id, cancellationToken);
        await adapter.NotifyTypingAsync(userId, conversation.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<List<InboxAssigneeResponse>> GetAssigneesAsync(Guid userId, CancellationToken cancellationToken = default)
        => await referenceRepository.GetAssigneesAsync(
            await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw InboxErrors.CompanyNotResolved, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxQuickReplyResponse>> GetQuickRepliesAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var (_, _, adapter) = await OpenAsync(userId, request.Id, cancellationToken);
        if (!CannedAnswerApps.IsSupported(adapter.AppCode))
            return [];

        return (await cannedAnswerService.GetListAsync(userId, new CannedAnswerListRequest(adapter.AppCode), cancellationToken))
            .Where(a => a.IsActive)
            .Select(a => new InboxQuickReplyResponse(a.Title, a.ShortCode, a.Content))
            .ToList();
    }

    /// <inheritdoc />
    public Task<Guid?> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken);

    // ══════════════════════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════════════════════

    private async Task<(InboxAccess Access, InboxConversation Conversation, IInboxChannelAdapter Adapter)> OpenAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken)
    {
        var access = await accessService.GetAsync(userId, cancellationToken);
        var conversation = await FindAsync(access, conversationId, cancellationToken);
        return (access, conversation, access.AdapterOf(conversation.Channel!.SourceCode));
    }

    private async Task<InboxConversation> FindAsync(InboxAccess access, Guid conversationId, CancellationToken cancellationToken)
        => await Visible(access).Include(c => c.Channel).FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken)
            ?? throw InboxErrors.ConversationNotFound;

    private async Task ProjectAndNotifyAsync(InboxConversation conversation, CancellationToken cancellationToken)
    {
        var result = await projector.ProjectAsync(conversation.Channel!.SourceCode, conversation.Id, cancellationToken);
        if (result is not null)
            await notifier.NotifyAsync(result.CompanyId, InboxNotifications.From(result));
    }

    private static List<Guid> AssigneeIds(IEnumerable<InboxConversation> conversations)
        => conversations.Where(c => c.AssignedUserId != null).Select(c => c.AssignedUserId!.Value).Distinct().ToList();

    private static string? UserName(Guid? userId, IReadOnlyDictionary<Guid, string> userNames)
        => userId is { } id && userNames.TryGetValue(id, out var name) ? name : null;

    private static InboxConversationListItemResponse ToListItem(InboxConversation c, IReadOnlyDictionary<Guid, string> userNames, DateTime now)
        => new(
            c.Id,
            c.ChannelId,
            InboxCodes.ConversationTypes.NameOf(c.TypeCode),
            InboxCodes.ConversationStatuses.NameOf(c.StatusCode),
            c.ContactName,
            c.ContactPhone,
            c.LastMessagePreview,
            c.LastMessageRoleCode is { } role ? InboxCodes.MessageRoles.NameOf(role) : null,
            c.LastMessageDate,
            c.ReplyDeadline,
            c.IsUrgent(now),
            c.SubjectTitle,
            c.SubjectImageUrl,
            c.UnreadCount,
            c.IsMarkedUnread,
            c.AssignedUserId,
            UserName(c.AssignedUserId, userNames),
            c.IsAiPaused,
            c.IsArchived,
            c.IsPinned,
            c.IsMuted,
            c.IsBlocked,
            c.IsHidden);

    private static InboxMessageResponse ToMessage(InboxMessage m, IReadOnlyDictionary<Guid, string> userNames, IReadOnlyDictionary<Guid, InboxMessage> messagesById)
        => new(
            m.Id,
            InboxCodes.MessageRoles.NameOf(m.RoleCode),
            m.Content,
            InboxText.ParseCards(m.CardsJson),
            UserName(m.SenderUserId, userNames),
            m.SentDate,
            m.DeliveryStatus == InboxCodes.DeliveryStatuses.Failed,
            m.ErrorMessage,
            m.IsLiked,
            m.ReplyToMessageId is not { } quotedId ? null
                : messagesById.TryGetValue(quotedId, out var quoted)
                    ? new InboxMessageQuote(quotedId, InboxCodes.MessageRoles.NameOf(quoted.RoleCode), InboxText.Preview(quoted.Content, quoted.CardsJson))
                    : new InboxMessageQuote(quotedId, null, null),
            m.Reaction,
            m.IsEdited);
}
