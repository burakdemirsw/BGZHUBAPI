using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Domain.Entities;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Services.Adapters;

/// <summary>
/// Pazaryeri ürün soruları (Trendyol, Hepsiburada ve soru adaptörü olan her pazaryeri). Soru konuşma, soru metni ve cevaplar
/// mesajdır; kanal hesabı eklenti kaydıdır. Okundu, atama ve arşiv pazaryerinde yoktur, Mesaj Merkezi'nde tutulur.
/// </summary>
public sealed class MarketplaceQuestionInboxAdapter(
    IMarketplaceQuestionRepository questionRepository,
    IMarketplaceQuestionService questionService,
    IMarketplaceQuestionAnswerService answerService,
    IMarketplaceQuestionCannedAnswerService cannedAnswerService,
    IEnumerable<IMarketplaceQuestionAnswerSender> senders) : IInboxChannelAdapter
{
    /// <summary>Pazaryerinin kabul ettiği en kısa cevap (MarketplaceQuestionAnswerService ile aynı).</summary>
    private const int MinAnswerLength = 10;
    private const int DefaultMaxAnswerLength = 2000;

    public string SourceCode => InboxCodes.Sources.MarketplaceQuestion;
    public string AppCode => "MARKETPLACE_QUESTIONS";
    public string MenuUrl => MarketplaceQuestionPushTypes.MenuUrl;
    public string Icon => "fa-solid fa-store";

    /// <inheritdoc />
    public InboxChannelCapabilities GetCapabilities(string channelCode)
        => new(
            senders.FirstOrDefault(s => s.ProviderCode == channelCode)?.MaxAnswerLength ?? DefaultMaxAnswerLength,
            MinAnswerLength,
            MaxReplies: 1,
            IsPublic: true,
            CanDraftWithAi: true);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxSourceChange>> GetChangesAsync(DateTime? since, int take, CancellationToken cancellationToken = default)
        => await questionRepository
            .GetWhere(q => since == null || q.UpdatedDate > since, tracking: false)
            .OrderBy(q => q.UpdatedDate)
            .Take(take)
            .Select(q => new InboxSourceChange(q.Id, q.UpdatedDate))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxSourceChange>> GetChangesAtAsync(DateTime updatedDate, CancellationToken cancellationToken = default)
        => await questionRepository
            .GetWhere(q => q.UpdatedDate == updatedDate, tracking: false)
            .Select(q => new InboxSourceChange(q.Id, q.UpdatedDate))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<InboxConversationSnapshot?> ReadAsync(Guid sourceId, CancellationToken cancellationToken = default)
    {
        var question = await questionRepository
            .GetWhere(q => q.Id == sourceId, tracking: false)
            .Include(q => q.Status)
            .Include(q => q.CompanyExtension).ThenInclude(ce => ce.Extension)
            .Include(q => q.Answers)
            .FirstOrDefaultAsync(cancellationToken);
        if (question is null)
            return null;

        var channel = question.CompanyExtension;
        var isOpen = question.Status?.IsOpen == true;

        return new InboxConversationSnapshot(
            question.Id,
            question.CompanyId,
            new InboxChannelSnapshot(channel.Extension.Code.ToLowerInvariant(), channel.Id.ToString(), channel.Id, channel.Extension.Name, channel.IsEnabled),
            InboxCodes.ConversationTypes.Question,
            isOpen ? InboxCodes.ConversationStatuses.Waiting
                : question.Answers.Any(a => !a.IsRejected) ? InboxCodes.ConversationStatuses.Answered
                : InboxCodes.ConversationStatuses.Closed,
            question.QuestionDate,
            ToMessages(question))
        {
            ExternalThreadId = question.ExternalQuestionId,
            ReplyDeadline = question.ExpireDate,
            // Son tarihi bildirmeyen pazaryerinde hedef cevap süresi aşılınca acil olur (MarketplaceQuestionUrgency).
            UrgentDate = question.ExpireDate is { } expireDate
                ? expireDate - MarketplaceQuestionUrgency.Window
                : question.QuestionDate + MarketplaceQuestionUrgency.Window,
            Contact = string.IsNullOrWhiteSpace(question.ExternalCustomerId)
                ? null
                : new InboxContactSnapshot(question.ExternalCustomerId, IsVerified: true),
            ContactName = question.CustomerName,
            SubjectTitle = question.ProductName ?? question.Subject,
            SubjectImageUrl = question.ImageUrl,
            SubjectUrl = question.ProductUrl,
        };
    }

    private static List<InboxMessageSnapshot> ToMessages(MarketplaceQuestion question)
        => question.Answers
            .Select(a => new InboxMessageSnapshot(a.Id, RoleOf(a.Source), a.AnswerText, a.AnswerDate ?? a.CreatedDate)
            {
                SenderUserId = a.AnsweredByUserId,
                DeliveryStatus = a.IsRejected ? InboxCodes.DeliveryStatuses.Failed : InboxCodes.DeliveryStatuses.Sent,
                ErrorMessage = a.IsRejected ? a.RejectReason : null,
            })
            .Prepend(new InboxMessageSnapshot(question.Id, InboxCodes.MessageRoles.Customer, question.QuestionText, question.QuestionDate))
            .ToList();

    private static byte RoleOf(string source) => source switch
    {
        MarketplaceQuestionAnswerSources.AiAuto => InboxCodes.MessageRoles.Assistant,
        MarketplaceQuestionAnswerSources.Marketplace => InboxCodes.MessageRoles.External,
        _ => InboxCodes.MessageRoles.Agent,
    };

    /// <inheritdoc />
    public async Task<InboxConversationContext> GetContextAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
    {
        var question = await questionService.GetByIdAsync(sourceId, cancellationToken);
        var isExpired = question.ExpireDate is { } expireDate && expireDate <= DateTime.UtcNow;
        var blockedReason = !question.IsOpen ? "Bu soru cevaplandığı ya da kapandığı için yeni cevap yazılamaz."
            : isExpired ? "Cevaplama süresi dolduğu için bu soru yanıtlanamaz."
            : senders.All(s => s.ProviderCode != question.ProviderCode.ToLowerInvariant()) ? $"{question.ProviderName} sorularına panelden cevap gönderilemiyor."
            : null;

        var product = new List<InboxContextItem>();
        if (!string.IsNullOrWhiteSpace(question.ProductName))
            product.Add(new InboxContextItem("Ürün", question.ProductName, question.ProductUrl, question.ImageUrl));
        AddIfAny(product, "Ürün kodu", question.ProductCode);
        AddIfAny(product, "Barkod", question.Barcode);

        var info = new List<InboxContextItem>();
        AddIfAny(info, "Soru no", question.ExternalQuestionId);
        AddIfAny(info, "Sipariş no", question.OrderNumber);
        AddIfAny(info, "Konu", question.Subject);
        AddIfAny(info, "Müşteri", question.CustomerName);

        var sections = new List<InboxContextSection>();
        if (product.Count > 0)
            sections.Add(new InboxContextSection("Ürün", "fa-solid fa-box", product));
        sections.Add(new InboxContextSection("Soru", "fa-regular fa-circle-question", info));

        return new InboxConversationContext(
            blockedReason is null,
            blockedReason,
            IsOnline: false,
            question.StatusName,
            $"{MenuUrl}?tab=all&q={Uri.EscapeDataString(question.ExternalQuestionId)}",
            sections,
            question.IsOpen ? ToDraft(question.AiDraft) : null);
    }

    private static void AddIfAny(List<InboxContextItem> items, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            items.Add(new InboxContextItem(label, value));
    }

    private static InboxDraftResponse? ToDraft(MarketplaceQuestionAiDraftInfo? draft)
        => draft is null || draft.Status != MarketplaceQuestionAiDraftStatuses.PendingReview || string.IsNullOrWhiteSpace(draft.AnswerText)
            ? null
            : new InboxDraftResponse(draft.AnswerText, draft.NeedsReview, draft.ReviewReason);

    /// <inheritdoc />
    public Task SendAsync(Guid userId, Guid sourceId, InboxOutgoingMessage message, CancellationToken cancellationToken = default)
        => answerService.SendAnswerAsync(new SendMarketplaceQuestionAnswerRequest(sourceId, message.Text), userId, cancellationToken);

    /// <inheritdoc />
    public async Task<InboxDraftResponse> CreateDraftAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
    {
        var draft = await answerService.CreateAiDraftAsync(new MarketplaceQuestionAiDraftRequest(sourceId), userId, cancellationToken);
        return new InboxDraftResponse(draft.AnswerText, draft.NeedsReview, draft.ReviewReason);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxQuickReplyResponse>> GetQuickRepliesAsync(Guid userId, CancellationToken cancellationToken = default)
        => (await cannedAnswerService.GetAllAsync(userId, cancellationToken))
            .Where(a => a.IsActive)
            .Select(a => new InboxQuickReplyResponse(a.Title, a.ShortCode, a.Content))
            .ToList();
}
