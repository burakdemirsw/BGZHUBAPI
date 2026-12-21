using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Extension.Application.Repositories;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.WhatsApp;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.WhatsApp;

/// <summary>
/// Sohbetler'den ve Sosyal Medya AI Asistanı'ndan WhatsApp'a cevap. WhatsApp serbest cevaba kişinin son mesajından sonra 24 saat
/// izin verir; süre geçince cevap alanı kapanır (sonrası ücretli şablon mesaj ister, burada yoktur). WhatsApp giden mesajı
/// bildirimle geri göndermez; gönderilen mesaj burada yazışmaya eklenir.
/// </summary>
public sealed class WhatsAppMessageService(
    IWhatsAppConversationRepository conversationRepository,
    IWhatsAppMessageRepository messageRepository,
    IMarketplaceCredentialProvider credentialProvider,
    ICompanyAccessService companyAccessService,
    WhatsAppGraphClient graphClient,
    IEnumerable<IWhatsAppConversationChangeListener> listeners) : IWhatsAppMessageService
{
    private const string ImageMediaType = "image";

    /// <summary>Üçten fazla seçenekte listeyi açan düğmenin yazısı.</summary>
    private const string ListButtonTitle = "Seçenekler";

    /// <inheritdoc />
    public async Task<WhatsAppReplyState> GetReplyStateAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await FindAsync(userId, conversationId, cancellationToken);
        var windowEnd = WindowEnd(conversation);
        var phone = WhatsAppCodes.DisplayPhone(conversation.CustomerWaId);
        return windowEnd > DateTime.UtcNow
            ? new WhatsAppReplyState(true, null, phone, windowEnd)
            : new WhatsAppReplyState(false, WhatsAppErrors.ReplyWindowClosed.Message, phone, windowEnd);
    }

    /// <inheritdoc />
    public async Task SendAsync(Guid userId, Guid conversationId, string text, CancellationToken cancellationToken = default)
    {
        var conversation = await FindAsync(userId, conversationId, cancellationToken);
        await SendAndLogAsync(conversation.Id, WhatsAppCodes.MessageRoles.Agent, userId, text,
            (accessToken, c) => graphClient.SendTextAsync(accessToken, c.PhoneNumberId, c.CustomerWaId, text, cancellationToken),
            null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<string> SendAssistantTextAsync(Guid conversationId, string text, CancellationToken cancellationToken = default)
        => SendAndLogAsync(conversationId, WhatsAppCodes.MessageRoles.Assistant, null, text,
            (accessToken, c) => graphClient.SendTextAsync(accessToken, c.PhoneNumberId, c.CustomerWaId, text, cancellationToken),
            null, cancellationToken);

    /// <inheritdoc />
    public async Task<string> SendAssistantCardsAsync(Guid conversationId, IReadOnlyList<WhatsAppCard> cards, CancellationToken cancellationToken = default)
    {
        // Her kart ayrı mesajdır; yazışmada ürün kartı olarak çizilir, metninde adı ve fiyatı durur (asistan geçmişte onu okur).
        string? lastId = null;
        foreach (var card in cards.Take(WhatsAppCodes.MaxProductCards))
        {
            var text = string.IsNullOrWhiteSpace(card.Subtitle) ? card.Title : $"{card.Title} ({card.Subtitle})";
            var attachment = new WhatsAppAttachment(WhatsAppCodes.AttachmentTypes.Template, NullIfBlank(card.ImageUrl))
            {
                Title = card.Title,
                Subtitle = NullIfBlank(card.Subtitle),
                Link = NullIfBlank(card.Url),
                MediaType = string.IsNullOrWhiteSpace(card.ImageUrl) ? null : ImageMediaType,
            };
            lastId = await SendAndLogAsync(conversationId, WhatsAppCodes.MessageRoles.Assistant, null, text,
                (accessToken, c) => graphClient.SendCardAsync(accessToken, c.PhoneNumberId, c.CustomerWaId, card, cancellationToken),
                [attachment], cancellationToken);
        }

        return lastId ?? throw WhatsAppErrors.RequestFailed("Gönderilecek ürün yok.");
    }

    /// <inheritdoc />
    public Task<string> SendAssistantQuickRepliesAsync(
        Guid conversationId, string text, IReadOnlyList<WhatsAppQuickReply> options, CancellationToken cancellationToken = default)
    {
        var sent = options.Take(WhatsAppCodes.InteractiveLimits.MaxListRows).ToList();
        // Yazışmada seçeneklerin adları da görünür (Sohbetler düğmeyi çizmez).
        var logged = sent.Count == 0 ? text : $"{text}\n{string.Join(" · ", sent.Select(o => o.Title))}";
        return SendAndLogAsync(conversationId, WhatsAppCodes.MessageRoles.Assistant, null, logged,
            (accessToken, c) => graphClient.SendChoicesAsync(accessToken, c.PhoneNumberId, c.CustomerWaId, text, sent, ListButtonTitle, cancellationToken),
            null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<string> SendAssistantImageAsync(Guid conversationId, string imageUrl, string note, CancellationToken cancellationToken = default)
        => SendAndLogAsync(conversationId, WhatsAppCodes.MessageRoles.Assistant, null, note,
            (accessToken, c) => graphClient.SendImageAsync(accessToken, c.PhoneNumberId, c.CustomerWaId, imageUrl, null, cancellationToken),
            [new WhatsAppAttachment(WhatsAppCodes.AttachmentTypes.Image, imageUrl) { MediaType = ImageMediaType }], cancellationToken);

    /// <summary>
    /// Mesajı gönderir ve yazışmaya yazar (asistanınki kullanıcısız). 24 saat geçtiyse hata fırlatır. attachments giden mesajın
    /// ekleridir; boşsa yalnız metin.
    /// </summary>
    private async Task<string> SendAndLogAsync(
        Guid conversationId, byte roleCode, Guid? userId, string text, Func<string, WhatsAppConversation, Task<string>> send,
        IReadOnlyList<WhatsAppAttachment>? attachments, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.Id == conversationId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw WhatsAppErrors.ConversationNotFound;
        if (!(WindowEnd(conversation) > DateTime.UtcNow))
            throw WhatsAppErrors.ReplyWindowClosed;

        var credentials = await credentialProvider.GetCredentialsAsync(conversation.CompanyId, WhatsAppCodes.ProviderCode, cancellationToken);
        var accessToken = credentials.Get(WhatsAppCodes.SettingKeys.AccessToken) ?? throw WhatsAppErrors.AccessTokenMissing;
        var messageId = await send(accessToken, conversation);

        var now = DateTime.UtcNow;
        var message = new WhatsAppMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            ExternalMessageId = messageId,
            RoleCode = roleCode,
            Text = text.Length > WhatsAppConversationWriter.MaxTextLength ? text[..WhatsAppConversationWriter.MaxTextLength] : text,
            SenderUserId = userId,
            SentDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };
        if (attachments is { Count: > 0 })
            WhatsAppConversationWriter.SetAttachments(message, attachments);
        await messageRepository.AddAsync(message);

        if (conversation.LastMessageDate is null || now > conversation.LastMessageDate)
            conversation.LastMessageDate = now;
        conversation.UpdatedDate = now;
        await conversationRepository.SaveChangesAsync();

        foreach (var listener in listeners)
            listener.OnConversationsChanged([conversation.Id]);
        return messageId;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime? WindowEnd(WhatsAppConversation conversation)
        => conversation.LastCustomerMessageDate?.AddHours(WhatsAppCodes.ReplyWindowHours);

    private async Task<WhatsAppConversation> FindAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.Id == conversationId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw WhatsAppErrors.ConversationNotFound;
        await companyAccessService.EnsureCanAccessCompanyAsync(userId, conversation.CompanyId, cancellationToken);
        return conversation;
    }
}
