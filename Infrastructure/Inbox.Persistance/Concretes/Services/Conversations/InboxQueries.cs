using System;
using System.Linq;
using Inbox.Application.DTOs;
using Inbox.Domain.Constants;
using Inbox.Domain.Entities;

namespace Inbox.Persistance.Concretes.Services.Conversations;

/// <summary>Liste görünümlerinin süzgeçleri; liste, görünüm sayıları ve hesap sayıları aynı kuralı kullanır.</summary>
internal static class InboxQueries
{
    /// <summary>Firmanın cevabını bekleyen; son cevap tarihi geçen soru cevaplanamadığı için dahil değildir.</summary>
    public static IQueryable<InboxConversation> WhereWaiting(this IQueryable<InboxConversation> query, DateTime utcNow)
        => query.Where(c => c.StatusCode == InboxCodes.ConversationStatuses.Waiting && (c.ReplyDeadline == null || c.ReplyDeadline > utcNow));

    public static IQueryable<InboxConversation> WhereUrgent(this IQueryable<InboxConversation> query, DateTime utcNow)
        => query.WhereWaiting(utcNow).Where(c => c.UrgentDate != null && c.UrgentDate <= utcNow);

    public static IQueryable<InboxConversation> WhereUnread(this IQueryable<InboxConversation> query)
        => query.Where(c => c.UnreadCount > 0 || c.IsMarkedUnread);

    /// <summary>Arşivdeki konuşma yalnız archived görünümündedir; tanınmayan görünüm "tümü" sayılır.</summary>
    public static IQueryable<InboxConversation> WhereView(this IQueryable<InboxConversation> query, string? view, Guid userId, DateTime utcNow)
    {
        var name = view?.Trim().ToLowerInvariant();
        if (name == InboxViews.Archived)
            return query.Where(c => c.IsArchived);

        query = query.Where(c => !c.IsArchived);
        return name switch
        {
            InboxViews.Waiting => query.WhereWaiting(utcNow),
            InboxViews.Urgent => query.WhereUrgent(utcNow),
            InboxViews.Unread => query.WhereUnread(),
            InboxViews.Mine => query.Where(c => c.AssignedUserId == userId),
            _ => query,
        };
    }

    /// <summary>WhereUrgent'in bellekteki karşılığı.</summary>
    public static bool IsUrgent(this InboxConversation conversation, DateTime utcNow)
        => conversation.StatusCode == InboxCodes.ConversationStatuses.Waiting
            && (conversation.ReplyDeadline == null || conversation.ReplyDeadline > utcNow)
            && conversation.UrgentDate <= utcNow;
}
