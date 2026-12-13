using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Conversation;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <summary>Sohbetin işaretleri: okunmadı, sabitleme, sessize alma, engelleme, etiketler ve "yazıyor" bilgisi.</summary>
public partial class StorefrontConversationService
{
    /// <inheritdoc />
    public Task<StorefrontConversationStateResponse> MarkUnreadAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default)
        => UpdateFlagAsync(userId, request.Id, s => s.IsMarkedUnread || s.UnreadCount > 0, s => s.IsMarkedUnread = true, cancellationToken);

    /// <inheritdoc />
    public Task<StorefrontConversationStateResponse> SetPinnedAsync(Guid userId, SetStorefrontConversationPinnedRequest request, CancellationToken cancellationToken = default)
        => UpdateFlagAsync(userId, request.Id, s => s.IsPinned == request.IsPinned, s => s.IsPinned = request.IsPinned, cancellationToken);

    /// <inheritdoc />
    public Task<StorefrontConversationStateResponse> SetMutedAsync(Guid userId, SetStorefrontConversationMutedRequest request, CancellationToken cancellationToken = default)
        => UpdateFlagAsync(userId, request.Id, s => s.IsMuted == request.IsMuted, s => s.IsMuted = request.IsMuted, cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontConversationStateResponse> SetBlockedAsync(Guid userId, SetStorefrontConversationBlockedRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: true, cancellationToken);

        // Kişi başka cihazdan açtığı sohbetle engeli aşamasın (telefonu biliniyorsa)
        var sessions = string.IsNullOrEmpty(session.VisitorPhone)
            ? [session]
            : await sessionRepository
                .GetWhere(s => s.CompanyId == companyId && s.VisitorPhone == session.VisitorPhone)
                .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var changed = sessions.Where(s => s.IsBlocked != request.IsBlocked).ToList();
        foreach (var item in changed)
        {
            item.IsBlocked = request.IsBlocked;
            item.BlockedByUserId = request.IsBlocked ? userId : null;
            item.BlockedDate = request.IsBlocked ? now : null;
            item.UpdatedDate = now;
        }

        if (changed.Count > 0)
        {
            await sessionRepository.SaveChangesAsync();
            foreach (var item in changed)
                await NotifyStateAsync(item);
        }

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<List<Guid>> SetLabelsAsync(Guid userId, SetStorefrontConversationLabelsRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: false, cancellationToken);
        var wanted = (request.LabelIds ?? []).ToHashSet();

        var validCount = await labelRepository
            .GetWhere(l => l.CompanyId == companyId && wanted.Contains(l.Id), tracking: false)
            .CountAsync(cancellationToken);
        if (validCount != wanted.Count)
            throw StorefrontErrors.ChatLabelNotFound;

        var current = await sessionLabelRepository.GetWhere(l => l.SessionId == session.Id).ToListAsync(cancellationToken);
        var removed = current.Where(l => !wanted.Contains(l.LabelId)).ToList();
        var added = wanted.Where(id => current.All(l => l.LabelId != id)).ToList();
        if (removed.Count == 0 && added.Count == 0)
            return [.. wanted];

        foreach (var label in removed)
            sessionLabelRepository.Remove(label);
        var now = DateTime.UtcNow;
        foreach (var labelId in added)
        {
            await sessionLabelRepository.AddAsync(new StorefrontChatSessionLabel
            {
                Id = Guid.NewGuid(),
                SessionId = session.Id,
                LabelId = labelId,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }
        await sessionLabelRepository.SaveChangesAsync();
        await NotifyStateAsync(session);
        return [.. wanted];
    }

    /// <inheritdoc />
    public async Task NotifyTypingAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, request.Id, tracking: false, cancellationToken);
        typingTracker.MarkOperatorTyping(session.Id);
    }

    /// <summary>Tek alanlık işaret değişikliği; zaten istenen durumdaysa yazılmaz ve bildirim gitmez.</summary>
    private async Task<StorefrontConversationStateResponse> UpdateFlagAsync(
        Guid userId, Guid sessionId, Func<StorefrontChatSession, bool> isCurrent, Action<StorefrontChatSession> apply, CancellationToken cancellationToken)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var session = await FindSessionAsync(companyId, sessionId, tracking: true, cancellationToken);
        if (!isCurrent(session))
        {
            apply(session);
            session.UpdatedDate = DateTime.UtcNow;
            await sessionRepository.SaveChangesAsync();
            await NotifyStateAsync(session);
        }

        return ToState(session, await GetStateUserNamesAsync(session, cancellationToken));
    }
}
