using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Inbox.Persistance.Concretes.Services.Adapters;

/// <summary>
/// Web sitesi sohbeti (E-Ticaret AI Asistanı). Oturum konuşmadır; kanal hesabı sitenin sohbet penceresidir (widget). Okundu,
/// atama, arşiv, sabitleme ve AI durumu oturumda tutulur: Sohbetler ekranıyla Mesaj Merkezi hep aynı durumu gösterir.
/// </summary>
public sealed class StorefrontChatInboxAdapter(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontConversationService conversationService,
    IStorefrontQuickReplyService quickReplyService,
    IAiCreditService aiCreditService) : IInboxChannelAdapter
{
    private const string ChannelCode = "website";
    /// <summary>Temsilci mesajının en uzun hâli (StorefrontConversationService ile aynı).</summary>
    private const int MaxMessageLength = 2000;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public string SourceCode => InboxCodes.Sources.StorefrontChat;
    public string AppCode => "STOREFRONT_ASSISTANT";
    public string MenuUrl => StorefrontPushTypes.ConversationsUrl;
    public string Icon => "fa-solid fa-globe";

    /// <inheritdoc />
    public InboxChannelCapabilities GetCapabilities(string channelCode)
        => new(
            MaxMessageLength,
            CanSendFiles: true,
            CanQuote: true,
            CanDeleteMessages: true,
            CanPauseAi: true,
            CanSendTyping: true,
            HasReadReceipts: true);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxSourceChange>> GetChangesAsync(DateTime? since, int take, CancellationToken cancellationToken = default)
        => await sessionRepository
            .GetWhere(s => s.LastMessageDate != null && (since == null || s.UpdatedDate > since), tracking: false)
            .OrderBy(s => s.UpdatedDate)
            .Take(take)
            .Select(s => new InboxSourceChange(s.Id, s.UpdatedDate))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxSourceChange>> GetChangesAtAsync(DateTime updatedDate, CancellationToken cancellationToken = default)
        => await sessionRepository
            .GetWhere(s => s.LastMessageDate != null && s.UpdatedDate == updatedDate, tracking: false)
            .Select(s => new InboxSourceChange(s.Id, s.UpdatedDate))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<InboxConversationSnapshot?> ReadAsync(Guid sourceId, CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetWhere(s => s.Id == sourceId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        if (session is null)
            return null;

        var widget = await widgetRepository
            .GetWhere(w => w.Id == session.WidgetId, tracking: false)
            .Select(w => new { w.CompanyExtensionId, w.AllowedDomains, w.Title, w.IsActive })
            .FirstOrDefaultAsync(cancellationToken);
        if (widget is null)
            return null;

        var messages = await messageRepository
            .GetWhere(m => m.SessionId == sourceId, tracking: false)
            .OrderBy(m => m.CreatedDate)
            .ToListAsync(cancellationToken);
        // Hiç mesajı olmayan oturum (pencere açılıp yazılmadan kapandı) konuşma sayılmaz.
        if (messages.Count == 0)
            return null;

        var customer = await GetCustomerAsync(session, cancellationToken);
        // AI sohbeti yürütürken cevabı o verir; temsilci devraldıysa ya da AI kredisi bittiyse müşterinin son mesajı cevap bekler.
        // Müşteri yetkiliye bildirilmesini istediyse AI cevaplasa da temsilci beklenir.
        var isWaiting = session.OperatorRequestedDate is not null
            || session.LastMessageRoleCode == StorefrontCodes.MessageRoles.Visitor
            && (session.IsAiPaused || !await aiCreditService.HasCreditAsync(session.CompanyId, AppCodes.StorefrontAssistant, cancellationToken));
        var visitorPhone = string.IsNullOrEmpty(session.VisitorPhone) ? null : "0" + session.VisitorPhone;

        return new InboxConversationSnapshot(
            session.Id,
            session.CompanyId,
            new InboxChannelSnapshot(ChannelCode, session.WidgetId.ToString(), widget.CompanyExtensionId, SiteName(widget.AllowedDomains, widget.Title), widget.IsActive),
            InboxCodes.ConversationTypes.Chat,
            isWaiting ? InboxCodes.ConversationStatuses.Waiting : InboxCodes.ConversationStatuses.Answered,
            session.CreatedDate,
            messages.Select(m => ToMessage(m, session)).ToList())
        {
            Contact = ToContact(session),
            ContactName = customer?.Name ?? NullIfBlank(session.VisitorName),
            ContactPhone = customer?.Phone ?? visitorPhone,
            ContactReadDate = session.VisitorReadDate,
            PanelState = new InboxPanelState(
                session.UnreadCount, session.IsMarkedUnread, session.AssignedUserId, session.IsAiPaused,
                session.IsArchived, session.IsPinned, session.IsMuted, session.IsBlocked),
        };
    }

    /// <summary>İlk izinli alan adı; yoksa sohbet başlığı.</summary>
    private static string SiteName(string allowedDomains, string title)
        => allowedDomains.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault()
            ?? NullIfBlank(title) ?? "Web sitesi";

    /// <summary>
    /// Sipariş bilgisi girilen müşterinin adı ve cep telefonu. Müşteri yalnız telefonuyla tanındıysa ziyaretçinin yazdığı ad
    /// önceliklidir (StorefrontConversationRules.DisplayName ile aynı kural).
    /// </summary>
    private async Task<(string? Name, string? Phone)?> GetCustomerAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        if (session.CustomerId is not { } customerId)
            return null;

        var name = await customerRepository
            .GetWhere(c => c.Id == customerId, tracking: false)
            .Select(c => c.FirstName + " " + c.LastName)
            .FirstOrDefaultAsync(cancellationToken);
        var phone = await communicationRepository
            .GetWhere(c => c.CustomerId == customerId && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile, tracking: false)
            .Select(c => c.CommAddress)
            .FirstOrDefaultAsync(cancellationToken);

        return (session.IsCustomerRecognized
            ? NullIfBlank(session.VisitorName) ?? NullIfBlank(name)
            : NullIfBlank(name) ?? NullIfBlank(session.VisitorName), phone);
    }

    /// <summary>Kaydolan müşteri kendi kaydıyla, yalnız telefon yazan ziyaretçi telefonuyla tanınır.</summary>
    private static InboxContactSnapshot? ToContact(StorefrontChatSession session)
        => session.CustomerId is { } customerId ? new InboxContactSnapshot($"customer:{customerId}", IsVerified: !session.IsCustomerRecognized, customerId)
            : !string.IsNullOrEmpty(session.VisitorPhone) ? new InboxContactSnapshot($"phone:{session.VisitorPhone}", IsVerified: false)
            : null;

    private static InboxMessageSnapshot ToMessage(StorefrontChatMessage message, StorefrontChatSession session)
        => new(message.Id, RoleOf(message.RoleCode), message.Content, message.CreatedDate)
        {
            SenderUserId = message.SenderUserId,
            CardsJson = message.CardsJson,
            // Son mesajın kısa metni ("Fotoğraf", "Belge: …") oturumda hazırdır.
            Preview = message.CreatedDate == session.LastMessageDate ? session.LastMessagePreview : null,
            ReplyToMessageId = message.ReplyToMessageId,
            DeliveryStatus = message.RoleCode == StorefrontCodes.MessageRoles.Visitor ? null : InboxCodes.DeliveryStatuses.Sent,
            IsLiked = message.IsLiked,
        };

    private static byte RoleOf(byte roleCode) => roleCode switch
    {
        StorefrontCodes.MessageRoles.Assistant => InboxCodes.MessageRoles.Assistant,
        StorefrontCodes.MessageRoles.Operator => InboxCodes.MessageRoles.Agent,
        _ => InboxCodes.MessageRoles.Customer,
    };

    /// <inheritdoc />
    public async Task<InboxConversationContext> GetContextAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
    {
        var detail = await conversationService.GetDetailAsync(userId, new StorefrontConversationIdRequest(sourceId), cancellationToken);
        var blockedReason = detail.State.IsBlocked ? "Bu kişi engelli; yazmak için önce engeli kaldırın."
            : detail.IsExpired ? "Sohbetin süresi doldu; ziyaretçi yeni mesajı göremez."
            : null;

        var sections = new List<InboxContextSection>();
        if (detail.Customer is { } customer)
            sections.Add(new InboxContextSection("Müşteri", "fa-regular fa-user", NotEmpty(
                new InboxContextItem("Ad soyad", customer.FullName),
                new InboxContextItem(customer.IsPhoneVerified ? "Telefon (doğrulandı)" : "Telefon", customer.Phone),
                new InboxContextItem("E-posta", customer.Email))));

        if (detail.Cart is { } cart)
            sections.Add(new InboxContextSection("Açık sepet", "fa-solid fa-cart-shopping",
                cart.Lines
                    .Select(l => new InboxContextItem(
                        l.VariantLabel is null ? l.ProductName : $"{l.ProductName} · {l.VariantLabel}",
                        $"{l.Quantity} adet · {Money(l.LineTotal, cart.CurrencyCode)}", l.ProductUrl, l.ImageUrl))
                    .Append(new InboxContextItem("Toplam", Money(cart.Total, cart.CurrencyCode)))
                    .ToList()));

        if (detail.Orders.Count > 0)
            sections.Add(new InboxContextSection("Siparişler", "fa-solid fa-bag-shopping",
                detail.Orders
                    .Select(o => new InboxContextItem(
                        o.OrderNumber ?? OrderStatusText(o.Status),
                        $"{Money(o.GrandTotal, o.CurrencyCode)} · {(o.OrderNumber is null ? o.PaymentMethodName ?? "" : OrderStatusText(o.Status))}".TrimEnd(' ', '·')))
                    .ToList()));

        if (detail.Rating is { } rating)
            sections.Add(new InboxContextSection("Puan", "fa-regular fa-star", NotEmpty(
                new InboxContextItem("Sohbete verilen puan", $"{rating.Score} / 5"),
                new InboxContextItem("Yorum", rating.Comment))));

        return new InboxConversationContext(
            blockedReason is null,
            blockedReason,
            detail.IsOnline,
            detail.IsOnline ? "Şu an sitede" : null,
            $"{MenuUrl}?id={sourceId}",
            sections);
    }

    private static List<InboxContextItem> NotEmpty(params InboxContextItem[] items)
        => items.Where(i => !string.IsNullOrWhiteSpace(i.Value)).ToList();

    private static string Money(decimal value, string currencyCode) => $"{value.ToString("N2", Turkish)} {currencyCode}";

    private static string OrderStatusText(string status) => status switch
    {
        "sent" => "İletildi",
        "failed" => "Oluşturulamadı",
        _ => "Sonuç bekleniyor",
    };

    /// <inheritdoc />
    public Task SendAsync(Guid userId, Guid sourceId, InboxOutgoingMessage message, CancellationToken cancellationToken = default)
    {
        var request = new SendStorefrontConversationMessageRequest(sourceId, message.Text, message.ReplyToMessageId, message.ClientMessageId);
        return message.File is { } file
            ? conversationService.SendFileAsync(userId, request, new StorefrontAttachmentFile(file.FileName, file.Length, file.Content), cancellationToken)
            : conversationService.SendMessageAsync(userId, request, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> ChangeStateAsync(Guid userId, Guid sourceId, InboxStateChange change, CancellationToken cancellationToken = default)
    {
        var id = new StorefrontConversationIdRequest(sourceId);
        switch (change.Kind)
        {
            case InboxStateChangeKind.Read:
                await conversationService.MarkReadAsync(userId, id, cancellationToken);
                break;
            case InboxStateChangeKind.Unread:
                await conversationService.MarkUnreadAsync(userId, id, cancellationToken);
                break;
            case InboxStateChangeKind.Assign:
                await conversationService.AssignAsync(userId, new AssignStorefrontConversationRequest(sourceId, change.AssigneeId), cancellationToken);
                break;
            case InboxStateChangeKind.Archive:
                await conversationService.SetArchivedAsync(userId, new SetStorefrontConversationArchivedRequest(sourceId, change.Value), cancellationToken);
                break;
            case InboxStateChangeKind.Pin:
                await conversationService.SetPinnedAsync(userId, new SetStorefrontConversationPinnedRequest(sourceId, change.Value), cancellationToken);
                break;
            case InboxStateChangeKind.AiPause:
                await conversationService.SetAiPausedAsync(userId, new SetStorefrontConversationAiRequest(sourceId, change.Value), cancellationToken);
                break;
            default:
                return false;
        }
        return true;
    }

    /// <inheritdoc />
    public Task DeleteMessageAsync(Guid userId, Guid sourceId, Guid messageId, CancellationToken cancellationToken = default)
        => conversationService.DeleteMessageAsync(userId, new DeleteStorefrontConversationMessageRequest(sourceId, messageId), cancellationToken);

    /// <inheritdoc />
    public Task NotifyTypingAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
        => conversationService.NotifyTypingAsync(userId, new StorefrontConversationIdRequest(sourceId), cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxQuickReplyResponse>> GetQuickRepliesAsync(Guid userId, CancellationToken cancellationToken = default)
        => (await quickReplyService.GetAllAsync(userId, cancellationToken))
            .Select(r => new InboxQuickReplyResponse(r.Title, r.ShortCode, r.Content))
            .ToList();

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
