using System;
using System.Linq;
using Inbox.Application.DTOs;
using Inbox.Domain.Constants;
using Inbox.Domain.Entities;

namespace Inbox.Persistance.Concretes.Services.Conversations;

/// <summary>Liste görünümlerinin süzgeçleri; liste, görünüm sayıları ve hesap sayıları aynı kuralı kullanır.</summary>
internal static class InboxQueries
{
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <summary>Şirketin, kullanıcının görebildiği kanallardaki (mesajı olan) konuşmaları; konuşma ve şikâyet uçları aynı kuralı kullanır.</summary>
    public static IQueryable<InboxConversation> WhereVisible(this IQueryable<InboxConversation> query, InboxAccess access)
        => query.Where(c => c.CompanyId == access.CompanyId && c.LastMessageDate != null && access.SourceCodes.Contains(c.Channel!.SourceCode));

    /// <summary>Türkiye günü olarak verilen aralığın UTC sınırları (bitiş günü dahil); tarih verilmezse null.</summary>
    public static (DateTime? From, DateTime? To) DayRange(DateTime? startDate, DateTime? endDate)
        => (startDate?.Date - TurkeyOffset, endDate?.Date.AddDays(1) - TurkeyOffset);

    /// <summary>Firmanın cevabını bekleyen; son cevap tarihi geçen soru cevaplanamadığı için dahil değildir.</summary>
    public static IQueryable<InboxConversation> WhereWaiting(this IQueryable<InboxConversation> query, DateTime utcNow)
        => query.Where(c => c.StatusCode == InboxCodes.ConversationStatuses.Waiting && (c.ReplyDeadline == null || c.ReplyDeadline > utcNow));

    public static IQueryable<InboxConversation> WhereUrgent(this IQueryable<InboxConversation> query, DateTime utcNow)
        => query.WhereWaiting(utcNow).Where(c => c.UrgentDate != null && c.UrgentDate <= utcNow);

    public static IQueryable<InboxConversation> WhereUnread(this IQueryable<InboxConversation> query)
        => query.Where(c => c.UnreadCount > 0 || c.IsMarkedUnread);

    /// <summary>Son mesaj tarihine göre, Türkiye günü (bitiş günü dahil).</summary>
    public static IQueryable<InboxConversation> WhereDates(this IQueryable<InboxConversation> query, DateTime? startDate, DateTime? endDate)
    {
        if (startDate is { } start)
        {
            var from = start.Date - TurkeyOffset;
            query = query.Where(c => c.LastMessageDate >= from);
        }
        if (endDate is { } end)
        {
            var to = end.Date.AddDays(1) - TurkeyOffset;
            query = query.Where(c => c.LastMessageDate < to);
        }
        return query;
    }

    /// <summary>Günlük listedekiler: arşivde ya da gizli olmayan konuşmalar.</summary>
    public static IQueryable<InboxConversation> WhereListed(this IQueryable<InboxConversation> query)
        => query.Where(c => !c.IsArchived && !c.IsHidden);

    public static bool IsHiddenView(string? view)
        => string.Equals(view?.Trim(), InboxViews.Hidden, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gizlenen konuşma yalnız hidden, arşivdeki yalnız archived görünümündedir; tanınmayan görünüm "tümü" sayılır. hidden
    /// görünümünü kimin okuyacağına çağıran bakar.
    /// </summary>
    public static IQueryable<InboxConversation> WhereView(this IQueryable<InboxConversation> query, string? view, Guid userId, DateTime utcNow)
    {
        var name = view?.Trim().ToLowerInvariant();
        if (name == InboxViews.Hidden)
            return query.Where(c => c.IsHidden);
        if (name == InboxViews.Archived)
            return query.Where(c => c.IsArchived && !c.IsHidden);

        query = query.WhereListed();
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
