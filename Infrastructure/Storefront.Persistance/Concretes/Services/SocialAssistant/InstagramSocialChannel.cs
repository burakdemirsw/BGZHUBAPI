using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Instagram doğrudan mesajları. Mesajları Instagram'ın okuma işi yazar (INSTAGRAM_MESSAGE_POLL); asistan yalnız okur ve
/// cevabını <see cref="IInstagramMessageService"/> ile gönderir. Ürünler Instagram'ın yana kayan görselli kartlarıyla gider.
/// </summary>
internal sealed class InstagramSocialChannel(
    IInstagramConversationRepository conversationRepository,
    IInstagramMessageRepository messageRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    IInstagramMessageService messageService) : ISocialChannel
{
    private const string ButtonTitle = "Sitede aç";

    public string ChannelCode => SocialAssistantCodes.Channels.Instagram;

    public SocialChannelProfile Profile { get; } = new(
        "Instagram", InstagramCodes.MaxMessageLength, InstagramCodes.TemplateLimits.MaxElements, InstagramCodes.ReplyWindowHours);

    /// <inheritdoc />
    public async Task<IReadOnlyList<SocialChannelAccount>> GetAccountsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var connections = await companyExtensionRepository
            .GetWhere(ce => ce.CompanyId == companyId && ce.Extension.Code == InstagramCodes.ProviderCode, tracking: false)
            .Select(ce => new { ce.Id, ce.ExtensionId, ce.IsEnabled })
            .ToListAsync(cancellationToken);
        if (connections.Count == 0)
            return [];

        var extensionIds = connections.Select(c => c.ExtensionId).Distinct().ToList();
        var usernames = await settingRepository
            .GetWhere(s => s.CompanyId == companyId && extensionIds.Contains(s.ExtensionId) && s.Key == InstagramCodes.SettingKeys.Username, tracking: false)
            .Select(s => new { s.ExtensionId, s.Value })
            .ToListAsync(cancellationToken);

        return connections
            .Select(c => new SocialChannelAccount(
                c.Id,
                usernames.FirstOrDefault(u => u.ExtensionId == c.ExtensionId)?.Value is { Length: > 0 } username ? "@" + username.Trim().TrimStart('@') : "Instagram",
                c.IsEnabled))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SocialPendingConversation>> GetPendingAsync(
        IReadOnlyCollection<Guid> companyExtensionIds, DateTime since, CancellationToken cancellationToken)
    {
        if (companyExtensionIds.Count == 0)
            return [];

        var windowStart = DateTime.UtcNow.AddHours(-InstagramCodes.ReplyWindowHours);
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
            SocialAssistantUsernames.Normalize(conversation.CustomerUsername),
            conversation.LastCustomerMessageDate?.AddHours(InstagramCodes.ReplyWindowHours),
            messages.Select(m => new SocialThreadMessage(m.Id, RoleOf(m.RoleCode), m.Text, AttachmentOf(m), m.SentDate)).ToList());
    }

    private static SocialAttachment? AttachmentOf(InstagramMessage message) => message.AttachmentType switch
    {
        null => null,
        "image" => new SocialAttachment(SocialAttachmentKind.Image, InstagramCodes.AttachmentLabel("image"), message.AttachmentUrl),
        "audio" => new SocialAttachment(SocialAttachmentKind.Audio, InstagramCodes.AttachmentLabel("audio"), message.AttachmentUrl),
        var type => new SocialAttachment(SocialAttachmentKind.Other, InstagramCodes.AttachmentLabel(type), message.AttachmentUrl),
    };

    private static SocialMessageRole RoleOf(byte roleCode) => roleCode switch
    {
        InstagramCodes.MessageRoles.Customer => SocialMessageRole.Customer,
        InstagramCodes.MessageRoles.Assistant => SocialMessageRole.Assistant,
        _ => SocialMessageRole.Agent,
    };

    /// <inheritdoc />
    public Task SendTextAsync(Guid conversationId, string text, CancellationToken cancellationToken)
        => messageService.SendAssistantTextAsync(conversationId, text, cancellationToken);

    /// <inheritdoc />
    public Task SendProductsAsync(Guid conversationId, IReadOnlyList<SocialProductCard> cards, CancellationToken cancellationToken)
        => messageService.SendAssistantCardsAsync(
            conversationId,
            cards.Select(c => new InstagramCard(c.Title, c.Subtitle, c.ImageUrl, c.Url, ButtonTitle)).ToList(),
            cancellationToken);

    /// <inheritdoc />
    public Task SendQuickRepliesAsync(Guid conversationId, string text, IReadOnlyList<SocialQuickReply> options, CancellationToken cancellationToken)
        => messageService.SendAssistantQuickRepliesAsync(
            conversationId, text, options.Select(o => new InstagramQuickReply(o.Title, o.Payload)).ToList(), cancellationToken);

    /// <inheritdoc />
    public Task SendImageAsync(Guid conversationId, string imageUrl, string note, CancellationToken cancellationToken)
        => messageService.SendAssistantImageAsync(conversationId, imageUrl, note, cancellationToken);
}
