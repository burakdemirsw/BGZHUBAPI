using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public sealed class StorefrontMessageService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontConversationService conversationService,
    IStorefrontProductService productService,
    IStorefrontVoiceService voiceService,
    IStorefrontLinkPreviewService linkPreviewService,
    IStorefrontChatNotifier notifier,
    IOptions<StorefrontChatOptions> options) : IStorefrontMessageService
{
    private const int MaxForwardTargets = 5;

    private static readonly JsonSerializerOptions CardJson = new(JsonSerializerDefaults.Web);

    // ══════════════════════════════════════════════════════════════════════════════
    // Mesajın kendisi
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<StorefrontConversationMessageResponse> SetReactionAsync(Guid userId, SetStorefrontMessageReactionRequest request, CancellationToken cancellationToken = default)
    {
        var emoji = StorefrontConversationRules.ReadReaction(request.Emoji);
        var (session, message) = await FindMessageAsync(userId, request.Id, request.MessageId, cancellationToken);
        if (message.RoleCode != StorefrontCodes.MessageRoles.Visitor)
            throw StorefrontErrors.ReactionNotAllowed;

        if (message.OperatorReaction == emoji)
            return await ToResponseAsync(session, message, cancellationToken);
        message.OperatorReaction = emoji;
        return await SaveAsync(session, message, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontConversationMessageResponse> EditAsync(Guid userId, EditStorefrontMessageRequest request, CancellationToken cancellationToken = default)
    {
        var text = StorefrontConversationRules.ReadOperatorText(request.Text);
        if (text.Length == 0)
            throw StorefrontErrors.MessageRequired;

        var (session, message) = await FindMessageAsync(userId, request.Id, request.MessageId, cancellationToken);
        // Sesli mesajın metni kaydın yazıya dökülmüş hâlidir; değiştirilirse kayıtla uyuşmaz.
        if (message.RoleCode != StorefrontCodes.MessageRoles.Operator || message.SenderUserId != userId || message.Content.Length == 0
            || StorefrontConversationRules.HasCard(message.CardsJson, StorefrontCodes.CardTypes.Voice))
            throw StorefrontErrors.MessageNotEditable;
        StorefrontConversationRules.EnsureWritable(session);

        if (message.Content == text)
            return await ToResponseAsync(session, message, cancellationToken);
        message.Content = text;
        message.EditedDate = DateTime.UtcNow;
        // Son mesajsa listedeki özeti de değişir
        if (session.LastMessageDate == message.CreatedDate)
            StorefrontConversationRules.SetLastMessage(session, message);
        return await SaveAsync(session, message, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontConversationMessageResponse> SetStarredAsync(Guid userId, SetStorefrontMessageStarredRequest request, CancellationToken cancellationToken = default)
    {
        var (session, message) = await FindMessageAsync(userId, request.Id, request.MessageId, cancellationToken);
        if (message.IsStarred == request.IsStarred)
            return await ToResponseAsync(session, message, cancellationToken);
        message.IsStarred = request.IsStarred;
        return await SaveAsync(session, message, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontLinkPreviewResponse?> GetLinkPreviewAsync(Guid userId, StorefrontMessageIdRequest request, CancellationToken cancellationToken = default)
    {
        var (_, message) = await FindMessageAsync(userId, request.Id, request.MessageId, cancellationToken);
        return await linkPreviewService.GetAsync(message.Content, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Gönderme
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<ForwardStorefrontMessageResponse> ForwardAsync(Guid userId, ForwardStorefrontMessageRequest request, CancellationToken cancellationToken = default)
    {
        var targets = request.TargetIds?.Where(id => id != Guid.Empty).Distinct().ToList() ?? [];
        if (targets.Count is 0 or > MaxForwardTargets)
            throw StorefrontErrors.ForwardTargetInvalid(MaxForwardTargets);

        var (_, message) = await FindMessageAsync(userId, request.Id, request.MessageId, cancellationToken);
        var cards = GetForwardableCards(message.CardsJson);
        if (message.Content.Length == 0 && cards.Count == 0)
            throw StorefrontErrors.MessageNotForwardable;

        var sentCount = 0;
        var errors = new List<string>();
        foreach (var targetId in targets)
        {
            try
            {
                await conversationService.SendCardsAsync(
                    userId, new SendStorefrontConversationMessageRequest(targetId, message.Content), cards, isForwarded: true, cancellationToken);
                sentCount++;
            }
            catch (AppException ex)
            {
                errors.Add(ex.Message);
            }
        }

        return new ForwardStorefrontMessageResponse(sentCount, errors.Distinct().ToList());
    }

    /// <summary>İletilebilecek kartlar. Ziyaretçinin fotoğrafı ve hazır tahmini görsel, temsilcinin gönderdiği fotoğraf gibi iletilir.</summary>
    private static List<StorefrontChatCard> GetForwardableCards(string? cardsJson)
    {
        if (string.IsNullOrWhiteSpace(cardsJson))
            return [];

        return (JsonSerializer.Deserialize<List<StorefrontChatCard>>(cardsJson, CardJson) ?? [])
            .Select(card => card switch
            {
                StorefrontPhotoCard { ImageUrl: { } url } => new StorefrontAttachmentCard(StorefrontCodes.AttachmentKinds.Image, url, "fotograf.jpg", 0),
                StorefrontTryOnImageCard { Status: StorefrontCodes.TryOnCardStatuses.Ready, ImageUrl: { } url }
                    => new StorefrontAttachmentCard(StorefrontCodes.AttachmentKinds.Image, url, "tahmini-gorsel.jpg", 0),
                StorefrontVoiceCard { Url: null } => null,
                StorefrontProductCard or StorefrontLinkCard or StorefrontAttachmentCard or StorefrontVoiceCard
                    or StorefrontLocationCard or StorefrontContactCard or StorefrontStickerCard => card,
                _ => null,
            })
            .OfType<StorefrontChatCard>()
            .ToList();
    }

    /// <inheritdoc />
    public async Task<SendStorefrontConversationMessageResponse> SendProductAsync(Guid userId, SendStorefrontProductRequest request, CancellationToken cancellationToken = default)
    {
        var productId = request.ProductId?.Trim();
        if (string.IsNullOrEmpty(productId))
            throw StorefrontErrors.ProductCardUnavailable;

        var session = await FindSessionAsync(userId, request.Id, cancellationToken);
        StorefrontConversationRules.EnsureWritable(session);
        var widget = await widgetRepository.GetWhere(w => w.Id == session.WidgetId, tracking: false).FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.WidgetNotFound;

        var product = await productService.GetProductAsync(widget, productId, cancellationToken);
        var card = product is { IsActive: true } ? StorefrontProductCards.Create(product, widget.AllowedDomains) : null;
        return await conversationService.SendCardsAsync(
            userId,
            new SendStorefrontConversationMessageRequest(session.Id, request.Text, ClientMessageId: request.ClientMessageId),
            [card ?? throw StorefrontErrors.ProductCardUnavailable],
            isForwarded: false,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SendStorefrontConversationMessageResponse> SendVoiceAsync(Guid userId, SendStorefrontVoiceRequest request, CancellationToken cancellationToken = default)
    {
        var recording = voiceService.Read(request.Audio, request.DurationSeconds);
        var session = await FindSessionAsync(userId, request.Id, cancellationToken);
        StorefrontConversationRules.EnsureWritable(session);

        var url = await voiceService.StoreAsync(session.CompanyId, session.Id, recording, cancellationToken)
            ?? throw StorefrontErrors.VoiceStoreFailed;
        var transcript = await voiceService.TranscribeAsync(session.CompanyId, session.Id, userId, recording, cancellationToken);
        return await conversationService.SendCardsAsync(
            userId,
            // Yazıya dökülen metin temsilci mesajının sınırına sığdırılır; kaydın kendisi tamdır
            new SendStorefrontConversationMessageRequest(session.Id, StorefrontConversationRules.TruncateOperatorText(transcript), ClientMessageId: request.ClientMessageId),
            [new StorefrontVoiceCard(url, recording.DurationSeconds)],
            isForwarded: false,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontVoiceSettingsResponse> GetVoiceSettingsAsync(CancellationToken cancellationToken = default)
        => new(options.Value.MaxVoiceSeconds, await voiceService.IsTranscriptionEnabledAsync(cancellationToken));

    // ══════════════════════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════════════════════

    private async Task<StorefrontChatSession> FindSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw StorefrontErrors.CompanyNotResolved;
        return await sessionRepository.GetWhere(s => s.Id == sessionId && s.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.ConversationNotFound;
    }

    private async Task<(StorefrontChatSession Session, StorefrontChatMessage Message)> FindMessageAsync(
        Guid userId, Guid sessionId, Guid messageId, CancellationToken cancellationToken)
    {
        var session = await FindSessionAsync(userId, sessionId, cancellationToken);
        var message = await messageRepository.GetWhere(m => m.Id == messageId && m.SessionId == session.Id).FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.ConversationMessageNotFound;
        return (session, message);
    }

    /// <summary>Değişikliği yazar ve açık panel ekranlarına mesajın son hâlini iletir; ziyaretçinin penceresi yoklarken öğrenir.</summary>
    private async Task<StorefrontConversationMessageResponse> SaveAsync(StorefrontChatSession session, StorefrontChatMessage message, CancellationToken cancellationToken)
    {
        message.UpdatedDate = DateTime.UtcNow;
        await messageRepository.SaveChangesAsync();
        var response = await ToResponseAsync(session, message, cancellationToken);
        await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(
            session.Id, StorefrontCodes.ActivityKinds.MessageChanged, response, IsMuted: session.IsMuted));
        return response;
    }

    private async Task<StorefrontConversationMessageResponse> ToResponseAsync(StorefrontChatSession session, StorefrontChatMessage message, CancellationToken cancellationToken)
    {
        Guid[] userIds = message.SenderUserId is { } senderId ? [senderId] : [];
        var userNames = await referenceRepository.GetUserNamesAsync(userIds, cancellationToken);
        var quotes = await StorefrontMessageQuotes.LoadAsync(messageRepository, session.Id, [message], cancellationToken);
        return StorefrontConversationRules.ToMessageResponse(message, userNames, StorefrontMessageQuotes.Find(message, quotes));
    }
}
