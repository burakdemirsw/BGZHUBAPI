using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>
/// Sohbetler'den Instagram'a cevap. Instagram cevaba kişinin son mesajından sonra 24 saat izin verir; süre geçince cevap
/// alanı kapanır. Giden mesaj Instagram'dan bildirimle de geri gelir; aynı mesaj kimliği ikinci kez yazılmaz.
/// Sosyal Medya AI Asistanı'nın cevapları da buradan gider (kullanıcısız, asistan cevabı olarak yazılır).
/// </summary>
public sealed class InstagramMessageService(
    IInstagramConversationRepository conversationRepository,
    IInstagramMessageRepository messageRepository,
    IMarketplaceCredentialProvider credentialProvider,
    ICompanyAccessService companyAccessService,
    InstagramGraphClient graphClient,
    IEnumerable<IInstagramConversationChangeListener> listeners,
    ILogger<InstagramMessageService> logger) : IInstagramMessageService
{
    /// <inheritdoc />
    public async Task<InstagramReplyState> GetReplyStateAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await FindAsync(userId, conversationId, tracking: false, cancellationToken);
        var windowEnd = WindowEnd(conversation);
        return windowEnd > DateTime.UtcNow
            ? new InstagramReplyState(true, null, conversation.CustomerUsername, windowEnd)
            : new InstagramReplyState(false, InstagramErrors.ReplyWindowClosed.Message, conversation.CustomerUsername, windowEnd);
    }

    /// <inheritdoc />
    public async Task SendAsync(Guid userId, Guid conversationId, string text, CancellationToken cancellationToken = default)
    {
        var conversation = await FindAsync(userId, conversationId, tracking: true, cancellationToken);
        if (!(WindowEnd(conversation) > DateTime.UtcNow))
            throw InstagramErrors.ReplyWindowClosed;

        var credentials = await credentialProvider.GetCredentialsAsync(conversation.CompanyId, InstagramCodes.ProviderCode, cancellationToken);
        var accessToken = credentials.Get(InstagramCodes.SettingKeys.AccessToken) ?? throw InstagramErrors.AccessTokenMissing;
        var messageId = await graphClient.SendTextAsync(accessToken, conversation.AccountExternalId, conversation.CustomerExternalId, text, cancellationToken);

        var now = DateTime.UtcNow;
        // Instagram'ın bildirimi gönderme yanıtından önce gelmiş olabilir: o kayıt panelden yazılan cevap olarak işaretlenir.
        var echoed = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == messageId)
            .FirstOrDefaultAsync(cancellationToken);
        if (echoed is null)
        {
            await messageRepository.AddAsync(new InstagramMessage
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                ExternalMessageId = messageId,
                RoleCode = InstagramCodes.MessageRoles.Agent,
                Text = text,
                SenderUserId = userId,
                SentDate = now,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }
        else
        {
            echoed.RoleCode = InstagramCodes.MessageRoles.Agent;
            echoed.SenderUserId = userId;
            echoed.UpdatedDate = now;
        }

        if (conversation.LastMessageDate is null || now > conversation.LastMessageDate)
            conversation.LastMessageDate = now;
        conversation.UpdatedDate = now;
        await conversationRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public Task<string> SendAssistantTextAsync(Guid conversationId, string text, CancellationToken cancellationToken = default)
        => SendAsAssistantAsync(conversationId, text,
            (accessToken, conversation) => graphClient.SendTextAsync(accessToken, conversation.AccountExternalId, conversation.CustomerExternalId, text, cancellationToken),
            cancellationToken);

    /// <inheritdoc />
    public Task<string> SendAssistantCardsAsync(Guid conversationId, IReadOnlyList<InstagramCard> cards, CancellationToken cancellationToken = default)
    {
        // Kartlar ek olarak saklanır (Sohbetler kart olarak çizer); metinde adları ve fiyatları durur, asistan geçmişte onu okur.
        var sent = cards.Take(InstagramCodes.TemplateLimits.MaxElements).ToList();
        var text = string.Join("\n", sent.Select(c => string.IsNullOrWhiteSpace(c.Subtitle) ? $"• {c.Title}" : $"• {c.Title} ({c.Subtitle})"));
        var attachments = sent
            .Select(c => new InstagramAttachment(InstagramCodes.AttachmentTypes.Template, NullIfBlank(c.ImageUrl))
            {
                Title = c.Title,
                Subtitle = NullIfBlank(c.Subtitle),
                Link = NullIfBlank(c.Url),
                MediaType = string.IsNullOrWhiteSpace(c.ImageUrl) ? null : ImageAttachmentType,
            })
            .ToList();
        return SendAsAssistantAsync(conversationId, text,
            (accessToken, conversation) => graphClient.SendGenericTemplateAsync(accessToken, conversation.AccountExternalId, conversation.CustomerExternalId, sent, cancellationToken),
            cancellationToken, attachments);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <inheritdoc />
    public Task<string> SendAssistantQuickRepliesAsync(
        Guid conversationId, string text, IReadOnlyList<InstagramQuickReply> options, CancellationToken cancellationToken = default)
    {
        var sent = options.Take(InstagramCodes.TemplateLimits.MaxQuickReplies).ToList();
        // Yazışmada düğmelerin adları da görünür (Sohbetler düğmeyi çizmez).
        var logged = sent.Count == 0 ? text : $"{text}\n{string.Join(" · ", sent.Select(o => o.Title))}";
        return SendAsAssistantAsync(conversationId, logged,
            (accessToken, conversation) => graphClient.SendQuickRepliesAsync(accessToken, conversation.AccountExternalId, conversation.CustomerExternalId, text, sent, cancellationToken),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<string> SendAssistantImageAsync(Guid conversationId, string imageUrl, string note, CancellationToken cancellationToken = default)
        => SendAsAssistantAsync(conversationId, note,
            (accessToken, conversation) => graphClient.SendImageAsync(accessToken, conversation.AccountExternalId, conversation.CustomerExternalId, imageUrl, cancellationToken),
            cancellationToken, [new InstagramAttachment(InstagramCodes.AttachmentTypes.Image, imageUrl) { MediaType = ImageAttachmentType }]);

    private const string ImageAttachmentType = "image";

    /// <summary>
    /// Asistanın mesajını gönderir ve yazışmaya asistan cevabı olarak yazar. attachments giden mesajın ekleridir (kalıcı
    /// adresleriyle: Instagram'ın adresleri bir süre sonra kapanır); boşsa yalnız metin.
    /// </summary>
    private async Task<string> SendAsAssistantAsync(
        Guid conversationId, string text, Func<string, InstagramConversation, Task<string>> send, CancellationToken cancellationToken,
        IReadOnlyList<InstagramAttachment>? attachments = null)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.Id == conversationId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw InstagramErrors.ConversationNotFound;
        if (!(WindowEnd(conversation) > DateTime.UtcNow))
            throw InstagramErrors.ReplyWindowClosed;

        var credentials = await credentialProvider.GetCredentialsAsync(conversation.CompanyId, InstagramCodes.ProviderCode, cancellationToken);
        var accessToken = credentials.Get(InstagramCodes.SettingKeys.AccessToken) ?? throw InstagramErrors.AccessTokenMissing;
        var messageId = await send(accessToken, conversation);

        var now = DateTime.UtcNow;
        // Instagram'ın bildirimi gönderme yanıtından önce gelmiş olabilir: o kayıt asistan cevabı olarak işaretlenir.
        var echoed = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == messageId)
            .FirstOrDefaultAsync(cancellationToken);
        InstagramMessage? added = null;
        if (echoed is null)
        {
            added = new InstagramMessage
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                ExternalMessageId = messageId,
                RoleCode = InstagramCodes.MessageRoles.Assistant,
                Text = text,
                SentDate = now,
                CreatedDate = now,
                UpdatedDate = now,
            };
            if (attachments is { Count: > 0 })
                InstagramConversationWriter.SetAttachments(added, attachments);
            await messageRepository.AddAsync(added);
        }
        else
        {
            MarkAsAssistant(echoed, text, now, attachments);
        }

        if (conversation.LastMessageDate is null || now > conversation.LastMessageDate)
            conversation.LastMessageDate = now;
        conversation.UpdatedDate = now;
        try
        {
            await conversationRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (added is not null)
        {
            // Mesaj gönderildi; Instagram'ın bildirimi aynı anda yazıldı. O kayıt asistan cevabı yapılır (yeniden gönderilmez,
            // temsilci yazmış sayılıp AI durmaz).
            messageRepository.Remove(added);
            var echo = await messageRepository
                .GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == messageId)
                .FirstOrDefaultAsync(cancellationToken);
            if (echo is not null)
                MarkAsAssistant(echo, text, now, attachments);
            else
                // Kopya yok: kayıt başka bir nedenle yazılamadı. Mesaj gitti; okuma işi onu Instagram uygulamasından yazılmış
                // sayıp ekler ve AI konuşmada durur. Sessiz kalmasın.
                logger.LogWarning(ex, "Asistanın Instagram mesajı gönderildi ama yazışmaya yazılamadı. ConversationId={ConversationId}", conversation.Id);
            await conversationRepository.SaveChangesAsync();
        }

        foreach (var listener in listeners)
            listener.OnConversationsChanged([conversation.Id]);
        return messageId;
    }

    /// <summary>Instagram'dan önce okunan kopya asistanın cevabı yapılır; ekleri gönderilenlerle (kalıcı adresleriyle) değişir.</summary>
    private static void MarkAsAssistant(InstagramMessage message, string text, DateTime now, IReadOnlyList<InstagramAttachment>? attachments = null)
    {
        message.RoleCode = InstagramCodes.MessageRoles.Assistant;
        if (string.IsNullOrWhiteSpace(message.Text))
            message.Text = text;
        if (attachments is { Count: > 0 })
            InstagramConversationWriter.SetAttachments(message, attachments);
        message.UpdatedDate = now;
    }

    private static DateTime? WindowEnd(InstagramConversation conversation)
        => conversation.LastCustomerMessageDate?.AddHours(InstagramCodes.ReplyWindowHours);

    private async Task<InstagramConversation> FindAsync(Guid userId, Guid conversationId, bool tracking, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.Id == conversationId, tracking)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw InstagramErrors.ConversationNotFound;
        await companyAccessService.EnsureCanAccessCompanyAsync(userId, conversation.CompanyId, cancellationToken);
        return conversation;
    }
}
