using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.WhatsApp;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// WhatsApp Business mesajları. Mesajları WhatsApp'ın bildirimi (webhook) yazar; asistan yalnız okur ve cevabını
/// <see cref="IWhatsAppMessageService"/> ile gönderir. Ürünler ayrı ayrı kart (görsel, ad, fiyat, "Sitede aç") olarak gider.
/// Kişinin "kullanıcı adı" numarasıdır (wa_id): engelli hesaplara numara yazılır.
/// </summary>
internal sealed class WhatsAppSocialChannel(
    IWhatsAppConversationRepository conversationRepository,
    IWhatsAppMessageRepository messageRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    IWhatsAppMessageService messageService) : ISocialChannel
{
    private const string ButtonTitle = "Sitede aç";

    public string ChannelCode => SocialAssistantCodes.Channels.WhatsApp;

    public SocialChannelProfile Profile { get; } = new(
        "WhatsApp", WhatsAppCodes.MaxMessageLength, WhatsAppCodes.MaxProductCards, WhatsAppCodes.ReplyWindowHours);

    /// <inheritdoc />
    public async Task<IReadOnlyList<SocialChannelAccount>> GetAccountsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var connections = await companyExtensionRepository
            .GetWhere(ce => ce.CompanyId == companyId && ce.Extension.Code == WhatsAppCodes.ProviderCode, tracking: false)
            .Select(ce => new { ce.Id, ce.ExtensionId, ce.IsEnabled })
            .ToListAsync(cancellationToken);
        if (connections.Count == 0)
            return [];

        var extensionIds = connections.Select(c => c.ExtensionId).Distinct().ToList();
        var phones = await settingRepository
            .GetWhere(s => s.CompanyId == companyId && extensionIds.Contains(s.ExtensionId) && s.Key == WhatsAppCodes.SettingKeys.DisplayPhoneNumber, tracking: false)
            .Select(s => new { s.ExtensionId, s.Value })
            .ToListAsync(cancellationToken);

        return connections
            .Select(c => new SocialChannelAccount(
                c.Id,
                phones.FirstOrDefault(p => p.ExtensionId == c.ExtensionId)?.Value is { Length: > 0 } phone ? phone.Trim() : "WhatsApp",
                c.IsEnabled))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SocialPendingConversation>> GetPendingAsync(
        IReadOnlyCollection<Guid> companyExtensionIds, DateTime since, CancellationToken cancellationToken)
    {
        if (companyExtensionIds.Count == 0)
            return [];

        var windowStart = DateTime.UtcNow.AddHours(-WhatsAppCodes.ReplyWindowHours);
        var from = since > windowStart ? since : windowStart;
        return await conversationRepository
            .GetWhere(c => companyExtensionIds.Contains(c.CompanyExtensionId) && c.LastCustomerMessageDate > from, tracking: false)
            .OrderBy(c => c.LastCustomerMessageDate)
            .Select(c => new SocialPendingConversation(c.Id, c.CompanyId, c.CompanyExtensionId, c.LastCustomerMessageDate!.Value))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SocialThread?> ReadAsync(Guid conversationId, int messageLimit, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository.GetWhere(c => c.Id == conversationId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
            return null;

        var messages = await messageRepository
            .GetWhere(m => m.ConversationId == conversationId, tracking: false)
            .OrderByDescending(m => m.SentDate)
            .Take(messageLimit)
            .ToListAsync(cancellationToken);
        messages.Reverse();

        return new SocialThread(
            conversation.Id,
            conversation.CompanyId,
            conversation.CompanyExtensionId,
            string.IsNullOrWhiteSpace(conversation.CustomerName) ? null : conversation.CustomerName.Trim(),
            SocialAssistantUsernames.Normalize(conversation.CustomerWaId),
            conversation.LastCustomerMessageDate?.AddHours(WhatsAppCodes.ReplyWindowHours),
            messages.Select(m => new SocialThreadMessage(m.Id, RoleOf(m.RoleCode), m.Text, AttachmentOf(m), m.SentDate)).ToList(),
            // Mesajı yazan numaranın sahibidir (WhatsApp doğrular): sipariş ve sorgulamada kod gönderilmeden kullanılabilir.
            StorefrontContactRules.TryNormalizeMobile(conversation.CustomerWaId));
    }

    private static SocialAttachment? AttachmentOf(WhatsAppMessage message) => message.AttachmentType switch
    {
        null => null,
        WhatsAppCodes.AttachmentTypes.Image => new SocialAttachment(SocialAttachmentKind.Image, WhatsAppCodes.AttachmentLabel(message.AttachmentType), message.AttachmentUrl),
        WhatsAppCodes.AttachmentTypes.Audio => new SocialAttachment(SocialAttachmentKind.Audio, WhatsAppCodes.AttachmentLabel(message.AttachmentType), message.AttachmentUrl),
        var type => new SocialAttachment(SocialAttachmentKind.Other, WhatsAppCodes.AttachmentLabel(type), message.AttachmentUrl),
    };

    private static SocialMessageRole RoleOf(byte roleCode) => roleCode switch
    {
        WhatsAppCodes.MessageRoles.Customer => SocialMessageRole.Customer,
        WhatsAppCodes.MessageRoles.Assistant => SocialMessageRole.Assistant,
        _ => SocialMessageRole.Agent,
    };

    /// <inheritdoc />
    public Task SendTextAsync(Guid conversationId, string text, CancellationToken cancellationToken)
        => messageService.SendAssistantTextAsync(conversationId, text, cancellationToken);

    /// <inheritdoc />
    public Task SendProductsAsync(Guid conversationId, IReadOnlyList<SocialProductCard> cards, CancellationToken cancellationToken)
        => messageService.SendAssistantCardsAsync(
            conversationId,
            cards.Select(c => new WhatsAppCard(c.Title, c.Subtitle, c.ImageUrl, c.Url, ButtonTitle)).ToList(),
            cancellationToken);

    /// <inheritdoc />
    public Task SendQuickRepliesAsync(Guid conversationId, string text, IReadOnlyList<SocialQuickReply> options, CancellationToken cancellationToken)
        => messageService.SendAssistantQuickRepliesAsync(
            conversationId, text, options.Select(o => new WhatsAppQuickReply(o.Title, o.Payload)).ToList(), cancellationToken);

    /// <inheritdoc />
    public Task SendImageAsync(Guid conversationId, string imageUrl, string note, CancellationToken cancellationToken)
        => messageService.SendAssistantImageAsync(conversationId, imageUrl, note, cancellationToken);
}
