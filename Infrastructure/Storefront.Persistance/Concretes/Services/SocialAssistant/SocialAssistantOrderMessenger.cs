using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sosyal medyadan verilen siparişin sonraki mesajları (havale takibi: "ödemeniz alındı", hatırlatma) konuşmaya kanaldan gider; site
/// sohbetine yazılmaz (oturumun mesajı yoktur).
/// </summary>
public interface ISocialOrderMessenger
{
    /// <summary>
    /// Mesajı konuşmaya gönderir. Gönderildiyse true; kanal bilinmiyorsa, konuşmanın cevap süresi dolduysa ya da gönderilemediyse
    /// false (SMS ayarı açıksa mesaj SMS ile yine gider).
    /// </summary>
    Task<bool> TrySendAsync(string channelCode, Guid conversationId, string text, CancellationToken cancellationToken);
}

internal sealed class SocialAssistantOrderMessenger(
    IEnumerable<ISocialChannel> channels,
    ILogger<SocialAssistantOrderMessenger> logger) : ISocialOrderMessenger
{
    public async Task<bool> TrySendAsync(string channelCode, Guid conversationId, string text, CancellationToken cancellationToken)
    {
        var channel = channels.FirstOrDefault(c => string.Equals(c.ChannelCode, channelCode, StringComparison.OrdinalIgnoreCase));
        if (channel is null)
            return false;

        try
        {
            // Kanal yalnız müşterinin son mesajından sonraki süre içinde mesaj kabul eder.
            var thread = await channel.ReadAsync(conversationId, 1, cancellationToken);
            if (thread is null || thread.ReplyWindowEnd is { } windowEnd && windowEnd <= DateTime.UtcNow)
            {
                logger.LogInformation("Sosyal medya sipariş mesajı gönderilmedi: konuşmanın cevap süresi doldu. Conversation={ConversationId}", conversationId);
                return false;
            }

            var max = channel.Profile.MaxTextLength;
            await channel.SendTextAsync(conversationId, text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…", cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sosyal medya sipariş mesajı gönderilemedi. Conversation={ConversationId}", conversationId);
            return false;
        }
    }
}
