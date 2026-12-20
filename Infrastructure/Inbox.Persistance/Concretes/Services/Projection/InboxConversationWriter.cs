using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Inbox.Domain.Entities;
using Inbox.Persistance.Concretes.Services.Common;
using Inbox.Persistance.Context;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Services.Projection;

/// <summary>
/// Adaptörün okuduğu kaydı Inbox tablolarına işler: hesap, kişi, konuşma ve mesajlar. Değişmeyen kayıt yeniden yazılmaz.
/// </summary>
public sealed class InboxConversationWriter(
    InboxDbContext context,
    IInboxRepository<InboxChannel> channelRepository,
    IInboxRepository<InboxContact> contactRepository,
    IInboxRepository<InboxContactIdentity> identityRepository,
    IInboxRepository<InboxConversation> conversationRepository,
    IInboxRepository<InboxMessage> messageRepository,
    IEnumerable<IInboxChannelAdapter> adapters)
{
    private const int ErrorMessageMaxLength = 500;
    private const int ReactionMaxLength = 32;

    public async Task<InboxProjectionResult?> WriteAsync(string sourceCode, Guid sourceId, CancellationToken cancellationToken)
    {
        var adapter = adapters.First(a => a.SourceCode == sourceCode);
        var snapshot = await adapter.ReadAsync(sourceId, cancellationToken);
        var conversation = await conversationRepository.GetWhere(c => c.Id == sourceId).FirstOrDefaultAsync(cancellationToken);

        if (snapshot is null)
        {
            // Kaynağın bütün mesajları silindi: konuşma listeden düşer, kayıt kalır.
            if (conversation is null || conversation.LastMessageDate is null)
                return null;
            messageRepository.RemoveRange(await messageRepository.GetWhere(m => m.ConversationId == sourceId).ToListAsync(cancellationToken));
            conversation.LastMessageDate = null;
            conversation.LastMessagePreview = null;
            conversation.LastMessageRoleCode = null;
            conversation.UnreadCount = 0;
            conversation.UpdatedDate = DateTime.UtcNow;
            await conversationRepository.SaveChangesAsync();
            return new InboxProjectionResult(conversation.CompanyId, sourceId, conversation.TypeCode, false, false, true, null);
        }

        var now = DateTime.UtcNow;
        var isNew = conversation is null;
        var existing = isNew ? [] : await messageRepository.GetWhere(m => m.ConversationId == sourceId).ToListAsync(cancellationToken);

        if (conversation is null)
        {
            conversation = new InboxConversation { Id = sourceId, CompanyId = snapshot.CompanyId, CreatedDate = snapshot.CreatedDate, UpdatedDate = now };
            await conversationRepository.AddAsync(conversation);
        }

        var channel = await GetChannelAsync(sourceCode, snapshot, now, cancellationToken);
        var contactId = await GetContactIdAsync(channel.Id, snapshot, now, cancellationToken);
        var addedMessages = await ApplyMessagesAsync(sourceId, snapshot.Messages, existing, now);

        ApplyConversation(conversation, snapshot, channel.Id, contactId);
        ApplyPanelState(conversation, snapshot, isNew, addedMessages.Count(m => m.RoleCode == InboxCodes.MessageRoles.Customer));

        if (!context.ChangeTracker.HasChanges())
            return null;

        conversation.UpdatedDate = now;
        await conversationRepository.SaveChangesAsync();
        return new InboxProjectionResult(
            conversation.CompanyId, sourceId, conversation.TypeCode, addedMessages.Count > 0,
            addedMessages.Any(m => m.RoleCode == InboxCodes.MessageRoles.Customer), conversation.IsMuted, conversation.LastMessageDate);
    }

    private async Task<InboxChannel> GetChannelAsync(string sourceCode, InboxConversationSnapshot snapshot, DateTime now, CancellationToken cancellationToken)
    {
        var source = snapshot.Channel;
        var channel = await channelRepository
            .GetWhere(c => c.ChannelCode == source.ChannelCode && c.ExternalAccountId == source.ExternalAccountId)
            .FirstOrDefaultAsync(cancellationToken);

        if (channel is null)
        {
            channel = new InboxChannel
            {
                Id = Guid.NewGuid(),
                CompanyId = snapshot.CompanyId,
                SourceCode = sourceCode,
                ChannelCode = source.ChannelCode,
                ExternalAccountId = source.ExternalAccountId,
                CompanyExtensionId = source.CompanyExtensionId,
                DisplayName = InboxText.Truncate(source.DisplayName, 150)!,
                IsActive = source.IsActive,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await channelRepository.AddAsync(channel);
        }
        else if (channel.IsActive != source.IsActive)
        {
            channel.IsActive = source.IsActive;
            channel.UpdatedDate = now;
        }
        return channel;
    }

    /// <summary>Kişinin kanaldaki hesabını bulur ya da açar. Aynı site müşterisi başka sitenin sohbetinde de aynı kişidir.</summary>
    private async Task<Guid?> GetContactIdAsync(Guid channelId, InboxConversationSnapshot snapshot, DateTime now, CancellationToken cancellationToken)
    {
        if (snapshot.Contact is not { } source)
            return null;

        var externalUserId = InboxText.Truncate(source.ExternalUserId, 150)!;
        var identity = await identityRepository
            .GetWhere(i => i.ChannelId == channelId && i.ExternalUserId == externalUserId)
            .Include(i => i.Contact)
            .FirstOrDefaultAsync(cancellationToken);
        var contact = identity?.Contact;

        if (contact is null && source.StorefrontCustomerId is { } customerId)
            contact = await contactRepository
                .GetWhere(c => c.CompanyId == snapshot.CompanyId && c.StorefrontCustomerId == customerId)
                .FirstOrDefaultAsync(cancellationToken);

        if (contact is null)
        {
            contact = new InboxContact { Id = Guid.NewGuid(), CompanyId = snapshot.CompanyId, StorefrontCustomerId = source.StorefrontCustomerId, CreatedDate = now, UpdatedDate = now };
            await contactRepository.AddAsync(contact);
        }

        if (identity is null)
            await identityRepository.AddAsync(new InboxContactIdentity
            {
                Id = Guid.NewGuid(),
                ContactId = contact.Id,
                ChannelId = channelId,
                ExternalUserId = externalUserId,
                IsVerified = source.IsVerified,
                CreatedDate = now,
                UpdatedDate = now,
            });

        // Eski bir konuşmanın yeniden işlenmesi dolu adı boşaltmasın.
        var name = InboxText.Truncate(snapshot.ContactName, 200) ?? contact.DisplayName;
        var phone = InboxText.Truncate(snapshot.ContactPhone, 20) ?? contact.Phone;
        if (contact.DisplayName != name || contact.Phone != phone)
        {
            contact.DisplayName = name;
            contact.Phone = phone;
            contact.UpdatedDate = now;
        }
        return contact.Id;
    }

    /// <summary>Mesajları kimliğiyle eşler; kaynakta olmayan (silinen) mesajı siler. Eklenenleri döner.</summary>
    private async Task<List<InboxMessage>> ApplyMessagesAsync(Guid conversationId, IReadOnlyList<InboxMessageSnapshot> sources, List<InboxMessage> existing, DateTime now)
    {
        var existingById = existing.ToDictionary(m => m.Id);
        var added = new List<InboxMessage>();

        foreach (var source in sources)
        {
            if (!existingById.Remove(source.Id, out var message))
            {
                message = new InboxMessage { Id = source.Id, ConversationId = conversationId, CreatedDate = now, UpdatedDate = now };
                added.Add(message);
            }

            message.RoleCode = source.RoleCode;
            message.SenderUserId = source.SenderUserId;
            message.Content = source.Content;
            message.CardsJson = source.CardsJson;
            message.Reaction = InboxText.Truncate(source.Reaction, ReactionMaxLength);
            message.IsEdited = source.IsEdited;
            message.ReplyToMessageId = source.ReplyToMessageId;
            message.DeliveryStatus = source.DeliveryStatus;
            message.ErrorMessage = InboxText.Truncate(source.ErrorMessage, ErrorMessageMaxLength);
            message.IsLiked = source.IsLiked;
            message.SentDate = source.SentDate;
        }

        await messageRepository.AddRangeAsync(added);
        messageRepository.RemoveRange(existingById.Values);
        return added;
    }

    private static void ApplyConversation(InboxConversation conversation, InboxConversationSnapshot snapshot, Guid channelId, Guid? contactId)
    {
        conversation.ChannelId = channelId;
        conversation.ContactId = contactId;
        conversation.TypeCode = snapshot.TypeCode;
        conversation.StatusCode = snapshot.StatusCode;
        conversation.ExternalThreadId = InboxText.Truncate(snapshot.ExternalThreadId, 150);
        conversation.ReplyDeadline = snapshot.ReplyDeadline;
        conversation.UrgentDate = snapshot.UrgentDate;
        conversation.ContactName = InboxText.Truncate(snapshot.ContactName, 200);
        conversation.ContactPhone = InboxText.Truncate(snapshot.ContactPhone, 20);
        conversation.SubjectTitle = InboxText.Truncate(snapshot.SubjectTitle, 500);
        conversation.SubjectImageUrl = InboxText.Truncate(snapshot.SubjectImageUrl, 1000);
        conversation.SubjectUrl = InboxText.Truncate(snapshot.SubjectUrl, 1000);
        conversation.ContactReadDate = snapshot.ContactReadDate;

        // Göndereni olmayan temsilci mesajı otomatik bilgidir (mesai dışı); son mesaj ve ilk cevap sayılmaz.
        var counted = snapshot.Messages
            .Where(m => m.RoleCode != InboxCodes.MessageRoles.Agent || m.SenderUserId is not null)
            .OrderBy(m => m.SentDate)
            .ToList();
        // Reddedilen cevap müşteriye ulaşmamıştır; listede sorunun kendisi görünür. Hiç yazışma yoksa (yalnız telefonunu bırakan
        // ziyaretçi) konuşma açıldığı tarihle listelenir, son mesajı boştur.
        var last = counted.LastOrDefault(m => m.DeliveryStatus != InboxCodes.DeliveryStatuses.Failed) ?? snapshot.Messages.LastOrDefault();
        conversation.LastMessageDate = last?.SentDate ?? snapshot.CreatedDate;
        conversation.LastMessageRoleCode = last?.RoleCode;
        conversation.LastMessagePreview = last is null ? null : InboxText.Preview(last.Preview ?? last.Content);
        conversation.FirstResponseDate = counted
            .FirstOrDefault(m => m.RoleCode != InboxCodes.MessageRoles.Customer && m.DeliveryStatus != InboxCodes.DeliveryStatuses.Failed)?.SentDate;
    }

    private static void ApplyPanelState(InboxConversation conversation, InboxConversationSnapshot snapshot, bool isNew, int newCustomerMessageCount)
    {
        if (snapshot.PanelState is { } state)
        {
            conversation.UnreadCount = state.UnreadCount;
            conversation.IsMarkedUnread = state.IsMarkedUnread;
            conversation.AssignedUserId = state.AssignedUserId;
            conversation.IsAiPaused = state.IsAiPaused;
            conversation.IsArchived = state.IsArchived;
            conversation.IsPinned = state.IsPinned;
            conversation.IsMuted = state.IsMuted;
            conversation.IsBlocked = state.IsBlocked;
            return;
        }

        // Kişi yeniden yazdıysa gizli yazışma listeye döner; cevabı (AI, Instagram uygulaması) aynı aktarımda gelmiş olsa da.
        if (!isNew && newCustomerMessageCount > 0)
            conversation.IsHidden = false;

        // Cevap beklemeyen (başka yerden cevaplanmış, kapanmış) soru okunmamış sayılmaz.
        if (snapshot.StatusCode != InboxCodes.ConversationStatuses.Waiting)
        {
            if (conversation.UnreadCount != 0)
                conversation.UnreadCount = 0;
            return;
        }

        conversation.UnreadCount += newCustomerMessageCount;
        if (!isNew && newCustomerMessageCount > 0)
            conversation.IsArchived = false;
    }
}
