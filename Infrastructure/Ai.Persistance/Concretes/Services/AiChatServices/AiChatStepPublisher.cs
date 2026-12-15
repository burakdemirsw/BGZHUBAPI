#nullable enable

using System;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Adımları soruyu sorana sırayla gönderir; cevabı bekletmez. Gönderilemeyen adım sohbeti etkilemez: ekran aynı adımları
/// sohbetin mesajlarıyla da alır.
/// </summary>
internal sealed class AiChatStepPublisher(IChatNotificationService notificationService, Guid conversationId, Guid? userId, ILogger logger)
{
    private readonly object _sync = new();
    private Task _pending = Task.CompletedTask;

    public void Publish(AiChatStep step)
    {
        if (userId is not { } receiverId)
            return;

        lock (_sync)
            _pending = SendAfterAsync(_pending, receiverId, step);
    }

    private async Task SendAfterAsync(Task previous, Guid receiverId, AiChatStep step)
    {
        await previous.ConfigureAwait(false);
        try
        {
            await notificationService.NotifyUserAsync(receiverId, AiChatStepNotification.EventName, new AiChatStepNotification(conversationId, step)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Sohbet adımı gönderilemedi. ConversationId={ConversationId}", conversationId);
        }
    }
}
