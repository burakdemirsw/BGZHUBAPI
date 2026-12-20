using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Domain.Entities;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.SocialAssistant;
using Storefront.Application.Services;

namespace Inbox.Persistance.Concretes.Services.Adapters;

/// <summary>
/// Instagram doğrudan mesajları (DM). Yazışma konuşma, kanal hesabı firmanın Instagram bağlantısıdır (eklenti kaydı). Okundu,
/// atama, arşiv, gizleme ve "AI durduruldu" Instagram'da tutulmaz, Mesaj Merkezi'nde durur. Sosyal Medya AI Asistanı'nın uygulamasıdır: lisansı
/// ve gizli menüsünün (/social-assistant/conversations) rol eşleşmesi olan görür; asistan açıksa cevaplarını o yazar.
/// </summary>
public sealed class InstagramDirectInboxAdapter(
    IInstagramConversationRepository conversationRepository,
    IInstagramMessageRepository messageRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    IInstagramMessageService messageService,
    ISocialAssistantChannelState assistantState) : IInboxChannelAdapter
{
    public string SourceCode => InboxCodes.Sources.InstagramDirect;
    public string AppCode => AppCodes.SocialAssistant;
    public string MenuUrl => SocialAssistantPushTypes.ChannelMenuUrl;
    public string Icon => "fa-brands fa-instagram";
    public byte ConversationTypeCode => InboxCodes.ConversationTypes.Direct;

    /// <inheritdoc />
    public InboxChannelCapabilities GetCapabilities(string channelCode) => new(InstagramCodes.MaxMessageLength, CanPauseAi: true, CanHide: true);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxSourceChange>> GetChangesAsync(DateTime? since, int take, CancellationToken cancellationToken = default)
        => await conversationRepository
            .GetWhere(c => c.LastMessageDate != null && (since == null || c.UpdatedDate > since), tracking: false)
            .OrderBy(c => c.UpdatedDate)
            .Take(take)
            .Select(c => new InboxSourceChange(c.Id, c.UpdatedDate))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxSourceChange>> GetChangesAtAsync(DateTime updatedDate, CancellationToken cancellationToken = default)
        => await conversationRepository
            .GetWhere(c => c.LastMessageDate != null && c.UpdatedDate == updatedDate, tracking: false)
            .Select(c => new InboxSourceChange(c.Id, c.UpdatedDate))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<InboxConversationSnapshot?> ReadAsync(Guid sourceId, CancellationToken cancellationToken = default)
    {
        var conversation = await conversationRepository.GetWhere(c => c.Id == sourceId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
            return null;

        var messages = await messageRepository
            .GetWhere(m => m.ConversationId == sourceId, tracking: false)
            .OrderBy(m => m.SentDate)
            .ToListAsync(cancellationToken);
        if (messages.Count == 0)
            return null;

        var connection = await companyExtensionRepository
            .GetWhere(ce => ce.Id == conversation.CompanyExtensionId, tracking: false)
            .Select(ce => new { ce.ExtensionId, ce.IsEnabled })
            .FirstOrDefaultAsync(cancellationToken);
        var accountUsername = connection is null ? null : await settingRepository
            .GetWhere(s => s.CompanyId == conversation.CompanyId && s.ExtensionId == connection.ExtensionId
                && s.Key == InstagramCodes.SettingKeys.Username, tracking: false)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);

        // Son sözü kişi söylediyse cevap bekler; Instagram cevaba 24 saat izin verir.
        var isWaiting = messages[^1].RoleCode == InstagramCodes.MessageRoles.Customer;
        var customerUsername = NullIfBlank(conversation.CustomerUsername);
        var idsByExternal = messages.GroupBy(m => m.ExternalMessageId).ToDictionary(g => g.Key, g => g.First().Id);
        var directLink = InstagramCodes.DirectLink(customerUsername);

        return new InboxConversationSnapshot(
            conversation.Id,
            conversation.CompanyId,
            new InboxChannelSnapshot(
                InstagramCodes.ProviderCode, conversation.AccountExternalId, conversation.CompanyExtensionId,
                NullIfBlank(accountUsername) is { } username ? "@" + username : "Instagram", connection?.IsEnabled ?? false),
            ConversationTypeCode,
            isWaiting ? InboxCodes.ConversationStatuses.Waiting : InboxCodes.ConversationStatuses.Answered,
            conversation.CreatedDate,
            messages.Select(m => ToMessage(m, idsByExternal, directLink)).ToList())
        {
            ExternalThreadId = conversation.CustomerExternalId,
            ReplyDeadline = isWaiting ? conversation.LastCustomerMessageDate?.AddHours(InstagramCodes.ReplyWindowHours) : null,
            Contact = new InboxContactSnapshot(conversation.CustomerExternalId, IsVerified: false),
            ContactName = NullIfBlank(conversation.CustomerName) ?? (customerUsername is null ? null : "@" + customerUsername),
        };
    }

    private static readonly JsonSerializerOptions PartJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Mesajın metni ekranda yazı olarak, ekleri parça olarak (fotoğraf, video, hikâye, ürün kartı…) gider; yazısı olmayan
    /// mesajın listede görünen özeti ilk ekin adıdır. Ürün kartlarının metni (adları ve fiyatları, asistan geçmişte onu okur)
    /// kartların yanında ikinci kez yazılmaz. Kişinin yanıtladığı mesaj yazışmada varsa alıntılanır.
    /// </summary>
    private static InboxMessageSnapshot ToMessage(InstagramMessage message, IReadOnlyDictionary<string, Guid> idsByExternal, string? directLink)
    {
        var isFromAccount = message.RoleCode != InstagramCodes.MessageRoles.Customer;
        var attachments = InstagramAttachment.Read(message);
        var parts = attachments.Select(a => ToPart(a, isFromAccount, directLink)).OfType<InboxMediaPart>().ToList();
        var firstLabel = attachments.Count > 0 ? InstagramCodes.AttachmentLabel(attachments[0].Type, isFromAccount) : null;
        var isProductCards = parts.Count > 0 && parts.All(p => p.Kind == InboxCodes.MediaKinds.Product);
        var text = isProductCards ? string.Empty : message.Text;

        return new InboxMessageSnapshot(message.Id, RoleOf(message.RoleCode), text, message.SentDate)
        {
            SenderUserId = message.SenderUserId,
            CardsJson = parts.Count == 0 ? null : JsonSerializer.Serialize(parts, PartJson),
            Preview = string.IsNullOrWhiteSpace(text) ? firstLabel : null,
            Reaction = message.Reaction,
            IsEdited = message.IsEdited,
            ReplyToMessageId = message.ReplyToExternalMessageId is { } replyTo && idsByExternal.TryGetValue(replyTo, out var quotedId) ? quotedId : null,
            DeliveryStatus = message.RoleCode == InstagramCodes.MessageRoles.Customer ? null : InboxCodes.DeliveryStatuses.Sent,
        };
    }

    /// <summary>
    /// Instagram ekinin ekrandaki parçası. Asistanın ürün kartları (template) Instagram'daki gibi kart olur: görsel, ad, fiyat,
    /// sitedeki sayfası; adı olmayan kart çizilmez. İçeriği verilmeyen mesajın açıklaması Instagram'da yazışmayı açan bağlantıyla
    /// gider.
    /// </summary>
    private static InboxMediaPart? ToPart(InstagramAttachment attachment, bool isFromAccount, string? directLink)
    {
        var label = InstagramCodes.AttachmentLabel(attachment.Type, isFromAccount);
        return attachment.Type switch
        {
            InstagramCodes.AttachmentTypes.Image => new InboxMediaPart(InboxCodes.MediaKinds.Image, attachment.Url, label),
            InstagramCodes.AttachmentTypes.AnimatedImage => new InboxMediaPart(InboxCodes.MediaKinds.Image, attachment.Url, label),
            InstagramCodes.AttachmentTypes.Sticker => new InboxMediaPart(InboxCodes.MediaKinds.Sticker, attachment.Url, label),
            InstagramCodes.AttachmentTypes.Video => new InboxMediaPart(InboxCodes.MediaKinds.Video, attachment.Url, label),
            InstagramCodes.AttachmentTypes.Audio => new InboxMediaPart(InboxCodes.MediaKinds.Audio, attachment.Url, label),
            InstagramCodes.AttachmentTypes.File => new InboxMediaPart(InboxCodes.MediaKinds.File, attachment.Url, label, attachment.Title),
            InstagramCodes.AttachmentTypes.Post or InstagramCodes.AttachmentTypes.Reel or InstagramCodes.AttachmentTypes.Ad
                => new InboxMediaPart(InboxCodes.MediaKinds.Share, attachment.Url, label, attachment.Title, attachment.Link, attachment.MediaType),
            InstagramCodes.AttachmentTypes.StoryReply or InstagramCodes.AttachmentTypes.StoryMention
                => new InboxMediaPart(InboxCodes.MediaKinds.Story, attachment.Url, label, MediaType: attachment.MediaType),
            InstagramCodes.AttachmentTypes.Ephemeral => new InboxMediaPart(InboxCodes.MediaKinds.Notice,
                Label: "Bir kez görüntülenebilen fotoğraf / video gönderdi. Instagram bu içeriği paylaşmıyor; görmek için Instagram'ı açın.",
                LinkUrl: directLink),
            InstagramCodes.AttachmentTypes.Unsupported => new InboxMediaPart(InboxCodes.MediaKinds.Notice,
                Label: "Instagram bu mesajın içeriğini paylaşmıyor (ör. paylaşılan bir Reels, gönderi ya da profil). Görmek için Instagram'ı açın.",
                LinkUrl: directLink),
            InstagramCodes.AttachmentTypes.Template => string.IsNullOrWhiteSpace(attachment.Title) ? null
                : new InboxMediaPart(InboxCodes.MediaKinds.Product, attachment.Url, attachment.Subtitle, attachment.Title, attachment.Link, attachment.MediaType),
            _ => attachment.Url is null ? null : new InboxMediaPart(InboxCodes.MediaKinds.File, attachment.Url, label),
        };
    }

    private static byte RoleOf(byte roleCode) => roleCode switch
    {
        InstagramCodes.MessageRoles.Agent => InboxCodes.MessageRoles.Agent,
        InstagramCodes.MessageRoles.External => InboxCodes.MessageRoles.External,
        InstagramCodes.MessageRoles.Assistant => InboxCodes.MessageRoles.Assistant,
        _ => InboxCodes.MessageRoles.Customer,
    };

    /// <inheritdoc />
    public async Task<InboxConversationContext> GetContextAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
    {
        var state = await messageService.GetReplyStateAsync(userId, sourceId, cancellationToken);
        var companyExtensionId = await conversationRepository
            .GetWhere(c => c.Id == sourceId, tracking: false)
            .Select(c => c.CompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        var hasAi = await assistantState.IsAiEnabledAsync(companyExtensionId, cancellationToken);
        var sections = new List<InboxContextSection>();
        if (state.Username is { } username)
        {
            sections.Add(new InboxContextSection("Kişi", "fa-brands fa-instagram",
            [
                new InboxContextItem("Instagram", "@" + username, $"https://www.instagram.com/{Uri.EscapeDataString(username)}/"),
            ]));
        }

        // Sosyal Medya AI Asistanı'nın yazışmada öğrendikleri (ad, telefon, izinler, puan).
        var learned = await assistantState.GetCustomerInfoAsync(sourceId, cancellationToken);
        if (learned.Count > 0)
            sections.Add(new InboxContextSection("AI'ın kaydettikleri", "fa-solid fa-robot", learned.Select(i => new InboxContextItem(i.Label, i.Value)).ToList()));

        // Kalan cevap süresini ekran konuşmanın ReplyDeadline'ından hesaplar.
        return new InboxConversationContext(
            state.CanReply,
            state.BlockedReason,
            IsOnline: false,
            StatusText: null,
            SourcePath: $"/conversations?platform={InstagramCodes.ProviderCode}",
            sections,
            HasAi: hasAi);
    }

    /// <inheritdoc />
    public Task SendAsync(Guid userId, Guid sourceId, InboxOutgoingMessage message, CancellationToken cancellationToken = default)
        => messageService.SendAsync(userId, sourceId, message.Text, cancellationToken);

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Instagram yazışması değişince Mesaj Merkezi'ne aktarılır.</summary>
public sealed class InstagramInboxListener(IInboxProjectionQueue queue) : IInstagramConversationChangeListener
{
    /// <inheritdoc />
    public void OnConversationsChanged(IReadOnlyCollection<Guid> conversationIds)
    {
        foreach (var id in conversationIds)
            queue.Enqueue(InboxCodes.Sources.InstagramDirect, id);
    }
}
