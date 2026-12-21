using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.WhatsApp;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.WhatsApp;

/// <summary>Firmanın açık WhatsApp bağlantısı: mesaj bu bağlantının yazışmasına yazılır.</summary>
public sealed record WhatsAppConnection(Guid CompanyId, Guid CompanyExtensionId);

/// <summary>
/// WhatsApp'tan gelen tek mesaj. CustomerWaId kişinin numarasıdır (wa_id), CustomerName WhatsApp profil adı. Ekler bildirimdeki
/// hâliyle (medya kimliğiyle) gelir; kalıcı hâlini yazıcı hazırlar.
/// </summary>
public sealed record WhatsAppIncomingMessage(
    string MessageId, string CustomerWaId, string? CustomerName, string Text, IReadOnlyList<WhatsAppIncomingAttachment> Attachments, DateTime SentDate)
{
    /// <summary>Kişinin yanıtladığı mesaj (WhatsApp'taki kimliği).</summary>
    public string? ReplyToMessageId { get; init; }
}

/// <summary>Giden mesajın durumu: kişi okudu (Date) ya da mesaj kişiye ulaşmadı (FailureReason dolu).</summary>
public sealed record WhatsAppMessageStatus(string MessageId, string CustomerWaId, DateTime Date, bool IsRead, string? FailureReason);

/// <summary>
/// Gelen mesajı firmanın WhatsApp yazışmasına yazar, kişinin tepkisini ve giden mesajların durumunu işler, değişen yazışmaları
/// Mesaj Merkezi'ne bildirir. Aynı mesaj kimliği ikinci kez yazılmaz. Medya <see cref="WhatsAppMediaStore"/> ile kalıcı yapılır.
/// </summary>
public sealed class WhatsAppConversationWriter(
    IWhatsAppConversationRepository conversationRepository,
    IWhatsAppMessageRepository messageRepository,
    IMarketplaceCredentialProvider credentialProvider,
    WhatsAppMediaStore mediaStore,
    IEnumerable<IWhatsAppConversationChangeListener> listeners,
    ILogger<WhatsAppConversationWriter> logger)
{
    /// <summary>Mesajın en uzun metni; fazlası kesilir.</summary>
    public const int MaxTextLength = 4096;

    private const int MaxNameLength = 200;
    private const int MaxReactionLength = 32;
    private const int MaxFailureLength = 500;

    /// <summary>Mesajı yazışmaya ekler; değişen yazışmanın kimliğini, değişmediyse (aynı mesaj yeniden geldi) null döner.</summary>
    public async Task<Guid?> ApplyAsync(WhatsAppConnection connection, string phoneNumberId, WhatsAppIncomingMessage incoming, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.CompanyExtensionId == connection.CompanyExtensionId && c.CustomerWaId == incoming.CustomerWaId)
            .FirstOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var name = NormalizeName(incoming.CustomerName);
        var isNewConversation = conversation is null;
        if (conversation is null)
        {
            conversation = new WhatsAppConversation
            {
                Id = Guid.NewGuid(),
                CompanyId = connection.CompanyId,
                CompanyExtensionId = connection.CompanyExtensionId,
                PhoneNumberId = phoneNumberId,
                CustomerWaId = incoming.CustomerWaId,
                CustomerName = name,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await conversationRepository.AddAsync(conversation);
        }
        else if (await messageRepository.GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == incoming.MessageId, tracking: false)
                     .AnyAsync(cancellationToken))
        {
            return null;
        }
        else if (name is not null && conversation.CustomerName != name)
        {
            conversation.CustomerName = name;
        }

        var accessToken = incoming.Attachments.Any(a => a.MediaId is not null) ? await GetAccessTokenAsync(conversation.CompanyId, cancellationToken) : null;
        var attachments = await mediaStore.PrepareAsync(conversation.CompanyId, conversation.Id, accessToken, incoming.Attachments, cancellationToken);
        var message = new WhatsAppMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            ExternalMessageId = incoming.MessageId,
            RoleCode = WhatsAppCodes.MessageRoles.Customer,
            Text = Shorten(incoming.Text, MaxTextLength),
            ReplyToExternalMessageId = incoming.ReplyToMessageId,
            SentDate = incoming.SentDate,
            CreatedDate = now,
            UpdatedDate = now,
        };
        SetAttachments(message, attachments);
        await messageRepository.AddAsync(message);

        if (conversation.LastCustomerMessageDate is null || incoming.SentDate > conversation.LastCustomerMessageDate)
            conversation.LastCustomerMessageDate = incoming.SentDate;
        if (conversation.LastMessageDate is null || incoming.SentDate > conversation.LastMessageDate)
            conversation.LastMessageDate = incoming.SentDate;
        conversation.UpdatedDate = now;

        try
        {
            await conversationRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Aynı bildirim aynı anda iki kez işlendi (Meta yeniden gönderdi): ilki yazdı, bu atlanır. Yazılamayan kayıtlar
            // bırakılır ki bildirimdeki sonraki mesaj kaydedilebilsin.
            logger.LogInformation(ex, "WhatsApp mesajı zaten yazılmış. MessageId={MessageId}", incoming.MessageId);
            messageRepository.Remove(message);
            if (isNewConversation)
                conversationRepository.Remove(conversation);
            return null;
        }
        return conversation.Id;
    }

    /// <summary>Kişinin bir mesaja tepkisi; emoji boşsa tepkisini geri aldı. Değişen yazışmanın kimliğini döner.</summary>
    public async Task<Guid?> ApplyReactionAsync(
        WhatsAppConnection connection, string customerWaId, string messageId, string? emoji, CancellationToken cancellationToken)
    {
        var (conversation, message) = await FindMessageAsync(connection, customerWaId, messageId, cancellationToken);
        if (conversation is null || message is null)
            return null;

        var value = NormalizeReaction(emoji);
        if (message.Reaction == value)
            return null;

        message.Reaction = value;
        await SaveUpdateAsync(conversation, message);
        return conversation.Id;
    }

    /// <summary>Giden mesajın durumu: okundu bilgisi yazışmaya, ulaşmadı bilgisi mesaja yazılır. Değişen yazışmanın kimliğini döner.</summary>
    public async Task<Guid?> ApplyStatusAsync(WhatsAppConnection connection, WhatsAppMessageStatus status, CancellationToken cancellationToken)
    {
        var (conversation, message) = await FindMessageAsync(connection, status.CustomerWaId, status.MessageId, cancellationToken);
        if (conversation is null || message is null || message.RoleCode == WhatsAppCodes.MessageRoles.Customer)
            return null;

        if (status.FailureReason is { } reason)
        {
            var value = Shorten(reason, MaxFailureLength);
            if (message.FailureReason == value)
                return null;
            message.FailureReason = value;
            await SaveUpdateAsync(conversation, message);
            return conversation.Id;
        }

        if (!status.IsRead || conversation.CustomerReadDate >= status.Date)
            return null;

        conversation.CustomerReadDate = status.Date;
        conversation.UpdatedDate = DateTime.UtcNow;
        await conversationRepository.SaveChangesAsync();
        return conversation.Id;
    }

    private async Task<(WhatsAppConversation? Conversation, WhatsAppMessage? Message)> FindMessageAsync(
        WhatsAppConnection connection, string customerWaId, string messageId, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.CompanyExtensionId == connection.CompanyExtensionId && c.CustomerWaId == customerWaId)
            .FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
            return (null, null);

        var message = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == messageId)
            .FirstOrDefaultAsync(cancellationToken);
        return (conversation, message);
    }

    private async Task SaveUpdateAsync(WhatsAppConversation conversation, WhatsAppMessage message)
    {
        var now = DateTime.UtcNow;
        message.UpdatedDate = now;
        conversation.UpdatedDate = now;
        await conversationRepository.SaveChangesAsync();
    }

    private async Task<string?> GetAccessTokenAsync(Guid companyId, CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, WhatsAppCodes.ProviderCode, cancellationToken);
            return credentials.Get(WhatsAppCodes.SettingKeys.AccessToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "WhatsApp erişim anahtarı okunamadı; medya indirilmedi. CompanyId={CompanyId}", companyId);
            return null;
        }
    }

    /// <summary>Bütün ekler AttachmentsJson'a, ilki (asistan ona bakar) AttachmentType / AttachmentUrl'ye yazılır.</summary>
    internal static void SetAttachments(WhatsAppMessage message, IReadOnlyList<WhatsAppAttachment> attachments)
    {
        message.AttachmentsJson = WhatsAppAttachment.Serialize(attachments);
        var first = attachments.Count > 0 ? attachments[0] : null;
        message.AttachmentType = first?.Type;
        message.AttachmentUrl = first?.Url is { Length: <= 2000 } url ? url : null;
    }

    private static string Shorten(string text, int maxLength) => text.Length > maxLength ? text[..maxLength] : text;

    private static string? NormalizeName(string? name)
    {
        var value = name?.Trim();
        return string.IsNullOrEmpty(value) ? null : Shorten(value, MaxNameLength);
    }

    private static string? NormalizeReaction(string? reaction)
    {
        var value = reaction?.Trim();
        return string.IsNullOrEmpty(value) ? null : Shorten(value, MaxReactionLength);
    }

    /// <summary>Değişen yazışmaları Mesaj Merkezi'ne (Sohbetler) aktarır; boşsa bir şey yapmaz.</summary>
    public void NotifyChanged(IReadOnlyCollection<Guid> conversationIds)
    {
        if (conversationIds.Count == 0)
            return;

        foreach (var listener in listeners)
            listener.OnConversationsChanged(conversationIds);
    }
}
