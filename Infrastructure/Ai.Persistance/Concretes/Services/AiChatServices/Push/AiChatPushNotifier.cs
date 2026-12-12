using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Push;

/// <summary>
/// AI Sohbet'in telefon bildirimleri. Bildirimde cevap değil soru yazar: cevaptaki satış / müşteri bilgisi kilit ekranında
/// görünmez. Aynı sohbetin sonraki bildirimi telefonda öncekinin yerine geçer.
/// </summary>
public sealed partial class AiChatPushNotifier(
    IMessageRepository messageRepository,
    IPushNotificationPublisher publisher,
    ILogger<AiChatPushNotifier> logger) : IAiChatPushNotifier
{
    private const int MaxQuestionLength = 120;

    /// <inheritdoc />
    public async Task NotifyAnswerIfUnseenAsync(AiChatAnswerPush answer, CancellationToken cancellationToken = default)
    {
        try
        {
            var isUnseen = await messageRepository
                .GetWhere(m => m.Id == answer.MessageId && !m.IsRead, tracking: false)
                .AnyAsync(cancellationToken);
            if (!isUnseen)
                return;

            await publisher.PublishAsync(new PushNotificationMessage(
                answer.CompanyId,
                AiChatPushTypes.AnswerReady,
                "Cevabınız hazır",
                FormatQuestion(answer.Question),
                $"/c/{answer.ConversationId}",
                $"ac-answer-{answer.ConversationId:N}",
                [answer.MessageId.ToString()],
                [answer.UserId]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "AI Sohbet cevap bildirimi gönderilemedi. ConversationId={ConversationId}", answer.ConversationId);
        }
    }

    /// <summary>Soru, eklenti etiketi (@trendyol) ve satır sonları olmadan, tek satır.</summary>
    private static string FormatQuestion(string question)
    {
        var text = WhitespaceRegex().Replace(MentionRegex().Replace(question, " "), " ").Trim();
        if (text.Length == 0)
            return "Sorunuzun cevabını görmek için dokunun.";
        return text.Length <= MaxQuestionLength ? text : text[..(MaxQuestionLength - 1)] + "…";
    }

    [GeneratedRegex(@"(?<!\S)@[\w-]+")]
    private static partial Regex MentionRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
