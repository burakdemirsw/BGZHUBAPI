using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Extension.Application.Repositories;
using Extension.Application.Services.WhatsApp;
using Extension.Domain.Entities;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.SocialAssistant;
using Storefront.Application.Services;

namespace Inbox.Persistance.Concretes.Services.Adapters;

/// <summary>
/// WhatsApp Business mesajları. Yazışma konuşma, kanal hesabı firmanın WhatsApp bağlantısıdır (eklenti kaydı). Okundu, atama,
/// arşiv, gizleme ve "AI durduruldu" WhatsApp'ta tutulmaz, Mesaj Merkezi'nde durur. Sosyal Medya AI Asistanı'nın uygulamasıdır:
/// lisansı ve gizli menüsünün (/social-assistant/conversations) rol eşleşmesi olan görür; asistan açıksa cevaplarını o yazar.
/// </summary>
public sealed class WhatsAppDirectInboxAdapter(
    IWhatsAppConversationRepository conversationRepository,
    IWhatsAppMessageRepository messageRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    IWhatsAppMessageService messageService,
    ISocialAssistantChannelState assistantState) : IInboxChannelAdapter
{
    private const string ChannelIcon = "fa-brands fa-whatsapp";

    public string SourceCode => InboxCodes.Sources.WhatsAppDirect;
    public string AppCode => AppCodes.SocialAssistant;
    public string MenuUrl => SocialAssistantPushTypes.ChannelMenuUrl;
    public string Icon => ChannelIcon;
    public byte ConversationTypeCode => InboxCodes.ConversationTypes.Direct;

    /// <inheritdoc />
    public InboxChannelCapabilities GetCapabilities(string channelCode) => new(WhatsAppCodes.MaxMessageLength, CanPauseAi: true, CanHide: true);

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
        var accountPhone = connection is null ? null : await settingRepository
            .GetWhere(s => s.CompanyId == conversation.CompanyId && s.ExtensionId == connection.ExtensionId
                && s.Key == WhatsAppCodes.SettingKeys.DisplayPhoneNumber, tracking: false)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);

        // Son sözü kişi söylediyse cevap bekler; WhatsApp serbest cevaba 24 saat izin verir.
        var isWaiting = messages[^1].RoleCode == WhatsAppCodes.MessageRoles.Customer;
        var phone = WhatsAppCodes.DisplayPhone(conversation.CustomerWaId);
        var idsByExternal = messages.GroupBy(m => m.ExternalMessageId).ToDictionary(g => g.Key, g => g.First().Id);

        return new InboxConversationSnapshot(
            conversation.Id,
            conversation.CompanyId,
            new InboxChannelSnapshot(
                WhatsAppCodes.ProviderCode, conversation.PhoneNumberId, conversation.CompanyExtensionId,
                NullIfBlank(accountPhone) ?? "WhatsApp", connection?.IsEnabled ?? false),
            ConversationTypeCode,
            isWaiting ? InboxCodes.ConversationStatuses.Waiting : InboxCodes.ConversationStatuses.Answered,
            conversation.CreatedDate,
            messages.Select(m => ToMessage(m, idsByExternal)).ToList())
        {
            ExternalThreadId = conversation.CustomerWaId,
            ReplyDeadline = isWaiting ? conversation.LastCustomerMessageDate?.AddHours(WhatsAppCodes.ReplyWindowHours) : null,
            Contact = new InboxContactSnapshot(conversation.CustomerWaId, IsVerified: false),
            ContactName = NullIfBlank(conversation.CustomerName) ?? phone,
            ContactPhone = phone,
            ContactReadDate = conversation.CustomerReadDate,
        };
    }

    private static readonly JsonSerializerOptions PartJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Mesajın metni ekranda yazı olarak, ekleri parça olarak (fotoğraf, video, konum, ürün kartı…) gider; yazısı olmayan mesajın
    /// listede görünen özeti ilk ekin adıdır. Ürün kartının metni (adı ve fiyatı, asistan geçmişte onu okur) kartın yanında ikinci
    /// kez yazılmaz. Kişinin yanıtladığı mesaj yazışmada varsa alıntılanır; kişiye ulaşmayan mesaj hatasıyla gösterilir.
    /// </summary>
    private static InboxMessageSnapshot ToMessage(WhatsAppMessage message, IReadOnlyDictionary<string, Guid> idsByExternal)
    {
        var attachments = WhatsAppAttachment.Read(message);
        var parts = attachments.Select(ToPart).OfType<InboxMediaPart>().ToList();
        var firstLabel = attachments.Count > 0 ? WhatsAppCodes.AttachmentLabel(attachments[0].Type) : null;
        var isProductCards = parts.Count > 0 && parts.All(p => p.Kind == InboxCodes.MediaKinds.Product);
        var text = isProductCards ? string.Empty : message.Text;
        var isCustomer = message.RoleCode == WhatsAppCodes.MessageRoles.Customer;

        return new InboxMessageSnapshot(message.Id, RoleOf(message.RoleCode), text, message.SentDate)
        {
            SenderUserId = message.SenderUserId,
            CardsJson = parts.Count == 0 ? null : JsonSerializer.Serialize(parts, PartJson),
            Preview = string.IsNullOrWhiteSpace(text) ? firstLabel : null,
            Reaction = message.Reaction,
            ReplyToMessageId = message.ReplyToExternalMessageId is { } replyTo && idsByExternal.TryGetValue(replyTo, out var quotedId) ? quotedId : null,
            DeliveryStatus = isCustomer ? null : message.FailureReason is null ? InboxCodes.DeliveryStatuses.Sent : InboxCodes.DeliveryStatuses.Failed,
            ErrorMessage = isCustomer ? null : message.FailureReason,
        };
    }

    /// <summary>
    /// WhatsApp ekinin ekrandaki parçası. Konum ve kişi kartı paylaşım olarak (adı ve bağlantısıyla), asistanın ürün kartı ürün kartı
    /// olarak çizilir; indirilemeyen medya ve içeriği verilmeyen mesaj açıklamayla gider.
    /// </summary>
    private static InboxMediaPart? ToPart(WhatsAppAttachment attachment)
    {
        var label = WhatsAppCodes.AttachmentLabel(attachment.Type);
        if (WhatsAppCodes.IsMediaAttachment(attachment.Type) && attachment.Url is null)
            return new InboxMediaPart(InboxCodes.MediaKinds.Notice, Label: $"{label} gönderdi; dosya indirilemedi. Görmek için WhatsApp'ı açın.");

        return attachment.Type switch
        {
            WhatsAppCodes.AttachmentTypes.Image => new InboxMediaPart(InboxCodes.MediaKinds.Image, attachment.Url, label),
            WhatsAppCodes.AttachmentTypes.Sticker => new InboxMediaPart(InboxCodes.MediaKinds.Sticker, attachment.Url, label),
            WhatsAppCodes.AttachmentTypes.Video => new InboxMediaPart(InboxCodes.MediaKinds.Video, attachment.Url, label),
            WhatsAppCodes.AttachmentTypes.Audio => new InboxMediaPart(InboxCodes.MediaKinds.Audio, attachment.Url, label),
            WhatsAppCodes.AttachmentTypes.File => new InboxMediaPart(InboxCodes.MediaKinds.File, attachment.Url, label, attachment.Title),
            WhatsAppCodes.AttachmentTypes.Location => new InboxMediaPart(InboxCodes.MediaKinds.Share, null, label, attachment.Title ?? "Konum", attachment.Url),
            WhatsAppCodes.AttachmentTypes.Contact => new InboxMediaPart(InboxCodes.MediaKinds.Share, null, label,
                string.Join(" · ", new[] { attachment.Title, attachment.Subtitle }.Where(v => !string.IsNullOrWhiteSpace(v)))),
            WhatsAppCodes.AttachmentTypes.Ad => new InboxMediaPart(InboxCodes.MediaKinds.Share, attachment.Url, label, attachment.Title, attachment.Link, attachment.MediaType),
            WhatsAppCodes.AttachmentTypes.Order => new InboxMediaPart(InboxCodes.MediaKinds.Notice,
                Label: "WhatsApp kataloğunuzdan sipariş gönderdi. Ayrıntısını görmek için WhatsApp'ı açın."),
            WhatsAppCodes.AttachmentTypes.Unsupported => new InboxMediaPart(InboxCodes.MediaKinds.Notice,
                Label: "WhatsApp bu mesajın içeriğini paylaşmıyor. Görmek için WhatsApp'ı açın."),
            WhatsAppCodes.AttachmentTypes.Template => string.IsNullOrWhiteSpace(attachment.Title) ? null
                : new InboxMediaPart(InboxCodes.MediaKinds.Product, attachment.Url, attachment.Subtitle, attachment.Title, attachment.Link, attachment.MediaType),
            _ => attachment.Url is null ? null : new InboxMediaPart(InboxCodes.MediaKinds.File, attachment.Url, label),
        };
    }

    private static byte RoleOf(byte roleCode) => roleCode switch
    {
        WhatsAppCodes.MessageRoles.Agent => InboxCodes.MessageRoles.Agent,
        WhatsAppCodes.MessageRoles.External => InboxCodes.MessageRoles.External,
        WhatsAppCodes.MessageRoles.Assistant => InboxCodes.MessageRoles.Assistant,
        _ => InboxCodes.MessageRoles.Customer,
    };

    /// <inheritdoc />
    public async Task<InboxConversationContext> GetContextAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
    {
        var state = await messageService.GetReplyStateAsync(userId, sourceId, cancellationToken);
        var conversation = await conversationRepository
            .GetWhere(c => c.Id == sourceId, tracking: false)
            .Select(c => new { c.CompanyExtensionId, c.CustomerWaId })
            .FirstOrDefaultAsync(cancellationToken);
        var hasAi = conversation is not null && await assistantState.IsAiEnabledAsync(conversation.CompanyExtensionId, cancellationToken);
        var sections = new List<InboxContextSection>();
        if (state.Phone is { } phone)
            sections.Add(new InboxContextSection("Kişi", ChannelIcon, [new InboxContextItem("WhatsApp", phone, WhatsAppCodes.ChatLink(conversation?.CustomerWaId))]));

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
            SourcePath: $"/conversations?platform={WhatsAppCodes.ProviderCode}",
            sections,
            HasAi: hasAi);
    }

    /// <inheritdoc />
    public Task SendAsync(Guid userId, Guid sourceId, InboxOutgoingMessage message, CancellationToken cancellationToken = default)
        => messageService.SendAsync(userId, sourceId, message.Text, cancellationToken);

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>WhatsApp yazışması değişince Mesaj Merkezi'ne aktarılır.</summary>
public sealed class WhatsAppInboxListener(IInboxProjectionQueue queue) : IWhatsAppConversationChangeListener
{
    /// <inheritdoc />
    public void OnConversationsChanged(IReadOnlyCollection<Guid> conversationIds)
    {
        foreach (var id in conversationIds)
            queue.Enqueue(InboxCodes.Sources.WhatsAppDirect, id);
    }
}
