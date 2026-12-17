using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>Firmanın açık Instagram bağlantısı: mesaj bu bağlantının yazışmasına yazılır.</summary>
public sealed record InstagramConnection(Guid CompanyId, Guid CompanyExtensionId);

/// <summary>
/// Instagram'dan gelen tek mesaj; bildirimden (webhook) de, mesajların Instagram'dan okunmasından da aynı biçimde gelir.
/// CustomerId kişinin hesaba özel Instagram kimliğidir (IGSID); IsFromAccount mesajı firmanın hesabı yazdıysa (Instagram
/// uygulamasından ya da Sohbetler'den) true'dur.
/// </summary>
public sealed record InstagramIncomingMessage(
    string MessageId, string CustomerId, bool IsFromAccount, bool IsDeleted, string Text, string? AttachmentType, string? AttachmentUrl, DateTime SentDate);

/// <summary>
/// Gelen mesajı firmanın Instagram yazışmasına yazar (ya da geri alınanı siler) ve değişen yazışmaları Mesaj Merkezi'ne
/// bildirir. Webhook ve Instagram'dan okuma (<see cref="InstagramPollService"/>) aynı yolu kullanır; aynı mesaj kimliği
/// ikinci kez yazılmaz.
/// </summary>
public sealed class InstagramConversationWriter(
    IInstagramConversationRepository conversationRepository,
    IInstagramMessageRepository messageRepository,
    IMarketplaceCredentialProvider credentialProvider,
    InstagramGraphClient graphClient,
    IEnumerable<IInstagramConversationChangeListener> listeners,
    ILogger<InstagramConversationWriter> logger)
{
    /// <summary>Instagram'ın gösteremediği mesajın metni (eki ve metni olmayan).</summary>
    public const string UnsupportedMessageText = "Instagram'ın gösteremediği bir mesaj";

    /// <summary>Mesajın en uzun metni; fazlası kesilir.</summary>
    public const int MaxTextLength = 4000;

    /// <summary>Mesajı yazışmaya ekler (ya da geri alınanı siler); değişen yazışmanın kimliğini, değişmediyse null döner.</summary>
    public async Task<Guid?> ApplyAsync(InstagramConnection connection, string accountId, InstagramIncomingMessage incoming, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.CompanyExtensionId == connection.CompanyExtensionId && c.CustomerExternalId == incoming.CustomerId)
            .FirstOrDefaultAsync(cancellationToken);

        if (incoming.IsDeleted)
            return conversation is null ? null : await DeleteMessageAsync(conversation, incoming.MessageId, cancellationToken);

        var now = DateTime.UtcNow;
        if (conversation is null)
        {
            conversation = new InstagramConversation
            {
                Id = Guid.NewGuid(),
                CompanyId = connection.CompanyId,
                CompanyExtensionId = connection.CompanyExtensionId,
                AccountExternalId = accountId,
                CustomerExternalId = incoming.CustomerId,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await FillCustomerAsync(conversation, cancellationToken);
            await conversationRepository.AddAsync(conversation);
        }
        else if (await messageRepository.GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == incoming.MessageId, tracking: false)
                     .AnyAsync(cancellationToken))
        {
            // Aynı mesaj yeniden geldi ya da Sohbetler'den giden cevabın kopyası
            return null;
        }

        var text = incoming.Text.Length > MaxTextLength ? incoming.Text[..MaxTextLength] : incoming.Text;
        await messageRepository.AddAsync(new InstagramMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            ExternalMessageId = incoming.MessageId,
            RoleCode = incoming.IsFromAccount ? InstagramCodes.MessageRoles.External : InstagramCodes.MessageRoles.Customer,
            Text = text,
            AttachmentType = incoming.AttachmentType,
            AttachmentUrl = incoming.AttachmentUrl,
            SentDate = incoming.SentDate,
            CreatedDate = now,
            UpdatedDate = now,
        });

        if (!incoming.IsFromAccount && (conversation.LastCustomerMessageDate is null || incoming.SentDate > conversation.LastCustomerMessageDate))
            conversation.LastCustomerMessageDate = incoming.SentDate;
        if (conversation.LastMessageDate is null || incoming.SentDate > conversation.LastMessageDate)
            conversation.LastMessageDate = incoming.SentDate;
        conversation.UpdatedDate = now;

        await conversationRepository.SaveChangesAsync();
        return conversation.Id;
    }

    /// <summary>Değişen yazışmaları Mesaj Merkezi'ne (Sohbetler) aktarır; boşsa bir şey yapmaz.</summary>
    public void NotifyChanged(IReadOnlyCollection<Guid> conversationIds)
    {
        if (conversationIds.Count == 0)
            return;

        foreach (var listener in listeners)
            listener.OnConversationsChanged(conversationIds);
    }

    private async Task<Guid?> DeleteMessageAsync(InstagramConversation conversation, string messageId, CancellationToken cancellationToken)
    {
        var message = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == messageId)
            .FirstOrDefaultAsync(cancellationToken);
        if (message is null)
            return null;

        messageRepository.Remove(message);
        conversation.LastMessageDate = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id && m.Id != message.Id, tracking: false)
            .MaxAsync(m => (DateTime?)m.SentDate, cancellationToken);
        conversation.UpdatedDate = DateTime.UtcNow;
        await conversationRepository.SaveChangesAsync();
        return conversation.Id;
    }

    /// <summary>Kişinin kullanıcı adı ve adı; okunamazsa yazışma adsız açılır, mesaj kaybolmaz.</summary>
    private async Task FillCustomerAsync(InstagramConversation conversation, CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(conversation.CompanyId, InstagramCodes.ProviderCode, cancellationToken);
            if (credentials.Get(InstagramCodes.SettingKeys.AccessToken) is not { } accessToken)
                return;
            var (username, name) = await graphClient.GetUserAsync(accessToken, conversation.CustomerExternalId, cancellationToken);
            conversation.CustomerUsername = username;
            conversation.CustomerName = name;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Instagram kişi bilgisi okunamadı. CompanyId={CompanyId}", conversation.CompanyId);
        }
    }
}
