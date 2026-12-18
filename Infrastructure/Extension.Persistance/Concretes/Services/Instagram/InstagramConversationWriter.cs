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
/// uygulamasından ya da Sohbetler'den) true'dur. Ekler Instagram'ın adresleriyle gelir; kalıcı hâlini yazıcı hazırlar.
/// </summary>
public sealed record InstagramIncomingMessage(
    string MessageId, string CustomerId, bool IsFromAccount, bool IsDeleted, string Text, IReadOnlyList<InstagramAttachment> Attachments, DateTime SentDate)
{
    /// <summary>Kişinin yanıtladığı mesaj (Instagram'daki kimliği); yalnız bildirimde gelir.</summary>
    public string? ReplyToMessageId { get; init; }

    /// <summary>
    /// Kişinin bu mesaja tepkisi (Instagram'dan okumada): null bilinmiyor (değiştirilmez), boş metin tepki yok.
    /// </summary>
    public string? Reaction { get; init; }
}

/// <summary>
/// Var olan mesajdaki değişiklik (bildirimden): kişinin tepkisi (Reaction; boş metin tepkisini geri aldı) ya da düzenlenen metin.
/// </summary>
public sealed record InstagramMessageChange(string MessageId, string CustomerId, string? Reaction = null, string? EditedText = null);

/// <summary>
/// Gelen mesajı firmanın Instagram yazışmasına yazar (ya da geri alınanı siler) ve değişen yazışmaları Mesaj Merkezi'ne
/// bildirir. Webhook ve Instagram'dan okuma (<see cref="InstagramPollService"/>) aynı yolu kullanır; aynı mesaj kimliği
/// ikinci kez yazılmaz, yeniden gelirse tepkisi, düzenlenen metni ve (eski kayıtta) ekleri güncellenir. Ekler
/// <see cref="InstagramMediaStore"/> ile kalıcı yapılır.
/// </summary>
public sealed class InstagramConversationWriter(
    IInstagramConversationRepository conversationRepository,
    IInstagramMessageRepository messageRepository,
    IMarketplaceCredentialProvider credentialProvider,
    InstagramGraphClient graphClient,
    InstagramMediaStore mediaStore,
    IEnumerable<IInstagramConversationChangeListener> listeners,
    ILogger<InstagramConversationWriter> logger)
{
    /// <summary>Mesajın en uzun metni; fazlası kesilir.</summary>
    public const int MaxTextLength = 4000;

    /// <summary>Tepkinin en uzun hâli (birleşik emojiler birkaç karakterdir).</summary>
    private const int MaxReactionLength = 32;

    /// <summary>
    /// Mesajı yazışmaya ekler (ya da geri alınanı siler); değişen yazışmanın kimliğini, değişmediyse null döner.
    /// allowInsert false ise yalnız var olan mesaj güncellenir (Instagram'dan okumada kalınan yerden eski mesajlar).
    /// </summary>
    public async Task<Guid?> ApplyAsync(
        InstagramConnection connection, string accountId, InstagramIncomingMessage incoming, CancellationToken cancellationToken, bool allowInsert = true)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.CompanyExtensionId == connection.CompanyExtensionId && c.CustomerExternalId == incoming.CustomerId)
            .FirstOrDefaultAsync(cancellationToken);

        if (incoming.IsDeleted)
            return conversation is null ? null : await DeleteMessageAsync(conversation, incoming.MessageId, cancellationToken);

        var now = DateTime.UtcNow;
        if (conversation is null)
        {
            if (!allowInsert)
                return null;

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
        else if (await messageRepository.GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == incoming.MessageId)
                     .FirstOrDefaultAsync(cancellationToken) is { } existing)
        {
            // Aynı mesaj yeniden geldi ya da Sohbetler'den giden cevabın kopyası: yalnız değişeni güncellenir
            return await UpdateAsync(conversation, existing, incoming, cancellationToken) ? conversation.Id : null;
        }
        else if (!allowInsert)
        {
            return null;
        }

        var text = Shorten(incoming.Text);
        var attachments = await mediaStore.PrepareAsync(conversation.CompanyId, conversation.Id, incoming.Attachments, cancellationToken);
        var message = new InstagramMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            ExternalMessageId = incoming.MessageId,
            RoleCode = incoming.IsFromAccount ? InstagramCodes.MessageRoles.External : InstagramCodes.MessageRoles.Customer,
            Text = text,
            ReplyToExternalMessageId = incoming.ReplyToMessageId,
            Reaction = NormalizeReaction(incoming.Reaction),
            SentDate = incoming.SentDate,
            CreatedDate = now,
            UpdatedDate = now,
        };
        SetAttachments(message, attachments);
        await messageRepository.AddAsync(message);

        if (!incoming.IsFromAccount && (conversation.LastCustomerMessageDate is null || incoming.SentDate > conversation.LastCustomerMessageDate))
            conversation.LastCustomerMessageDate = incoming.SentDate;
        if (conversation.LastMessageDate is null || incoming.SentDate > conversation.LastMessageDate)
            conversation.LastMessageDate = incoming.SentDate;
        conversation.UpdatedDate = now;

        await conversationRepository.SaveChangesAsync();
        return conversation.Id;
    }

    /// <summary>Bildirimdeki tepkiyi ya da düzenlemeyi mesaja yazar; değişen yazışmanın kimliğini, değişmediyse null döner.</summary>
    public async Task<Guid?> ApplyChangeAsync(InstagramConnection connection, InstagramMessageChange change, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.CompanyExtensionId == connection.CompanyExtensionId && c.CustomerExternalId == change.CustomerId)
            .FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
            return null;

        var message = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == change.MessageId)
            .FirstOrDefaultAsync(cancellationToken);
        if (message is null)
            return null;

        var isChanged = false;
        if (change.Reaction is not null)
            isChanged |= SetReaction(message, change.Reaction);
        if (change.EditedText is { Length: > 0 } edited && message.RoleCode == InstagramCodes.MessageRoles.Customer)
            isChanged |= SetText(message, edited);
        if (!isChanged)
            return null;

        await SaveUpdateAsync(conversation, message);
        return conversation.Id;
    }

    /// <summary>
    /// Yeniden gelen mesajın değişeni: kişinin tepkisi, düzenlenen metni (yalnız kişinin ve Instagram uygulamasından yazılan
    /// mesajda; panelden ve asistandan gidenin metni bizimdir) ve bu alanlar açılmadan önce yazılmış mesajın ekleri.
    /// </summary>
    private async Task<bool> UpdateAsync(InstagramConversation conversation, InstagramMessage message, InstagramIncomingMessage incoming, CancellationToken cancellationToken)
    {
        var isChanged = incoming.Reaction is not null && SetReaction(message, incoming.Reaction);

        if ((message.RoleCode is InstagramCodes.MessageRoles.Customer or InstagramCodes.MessageRoles.External) && incoming.Text.Length > 0)
            isChanged |= SetText(message, incoming.Text);

        if (message.AttachmentsJson is null && incoming.Attachments.Count > 0
            && (message.AttachmentType is null || message.AttachmentType == InstagramCodes.AttachmentTypes.Unsupported))
        {
            SetAttachments(message, await mediaStore.PrepareAsync(conversation.CompanyId, conversation.Id, incoming.Attachments, cancellationToken));
            isChanged = true;
        }

        if (!isChanged)
            return false;

        await SaveUpdateAsync(conversation, message);
        return true;
    }

    private async Task SaveUpdateAsync(InstagramConversation conversation, InstagramMessage message)
    {
        var now = DateTime.UtcNow;
        message.UpdatedDate = now;
        conversation.UpdatedDate = now;
        await conversationRepository.SaveChangesAsync();
    }

    private static bool SetReaction(InstagramMessage message, string reaction)
    {
        var value = NormalizeReaction(reaction);
        if (message.Reaction == value)
            return false;
        message.Reaction = value;
        return true;
    }

    /// <summary>Düzenlenen metin; önceden metni olan mesaj "düzenlendi" olarak işaretlenir.</summary>
    private static bool SetText(InstagramMessage message, string text)
    {
        var value = Shorten(text);
        if (message.Text == value)
            return false;
        if (message.Text.Length > 0)
            message.IsEdited = true;
        message.Text = value;
        return true;
    }

    /// <summary>Bütün ekler AttachmentsJson'a, ilki (asistan ona bakar) AttachmentType / AttachmentUrl'ye yazılır.</summary>
    internal static void SetAttachments(InstagramMessage message, IReadOnlyList<InstagramAttachment> attachments)
    {
        message.AttachmentsJson = InstagramAttachment.Serialize(attachments);
        var first = attachments.Count > 0 ? attachments[0] : null;
        message.AttachmentType = first?.Type;
        message.AttachmentUrl = first?.Url is { Length: <= 2000 } url ? url : null;
    }

    private static string Shorten(string text) => text.Length > MaxTextLength ? text[..MaxTextLength] : text;

    private static string? NormalizeReaction(string? reaction)
    {
        var value = reaction?.Trim();
        return string.IsNullOrEmpty(value) ? null : value.Length > MaxReactionLength ? value[..MaxReactionLength] : value;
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
