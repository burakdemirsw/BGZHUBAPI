using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Webhook endpoint'leri - Facebook, WhatsApp, Instagram vb. platformlardan gelen mesajlar için.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class WebhookController : ControllerBase
{
    private readonly IMessageService _messageService;
    private readonly IConversationService _conversationService;
    private readonly IChatNotificationService _chatNotificationService;

    public WebhookController(
        IMessageService messageService,
        IConversationService conversationService,
        IChatNotificationService chatNotificationService)
    {
        _messageService = messageService;
        _conversationService = conversationService;
        _chatNotificationService = chatNotificationService;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // TEST ENDPOINT'LERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// SignalR push testi - Sadece bildirim gönderir, DB'ye kaydetmez.
    /// </summary>
    [HttpPost("test/push")]
    [Authorize(AuthenticationSchemes = "Admin")]
    public async Task<IActionResult> TestPushAsync([FromBody] TestPushRequest request)
    {
        await _chatNotificationService.NotifyNewMessageAsync(
            request.ConversationId,
            new ChatMessageNotification(
                Guid.NewGuid(),
                request.ConversationId,
                request.Text,
                null,
                "test",
                false,
                DateTime.UtcNow
            ));

        return Ok(ApiResponse<object>.Success(new { Message = "Push sent!", ConversationId = request.ConversationId }));
    }

    /// <summary>
    /// Tam akış testi - DB'ye kaydeder ve SignalR push gönderir.
    /// </summary>
    [HttpPost("test/full")]
    [Authorize(AuthenticationSchemes = "Admin")]
    public async Task<IActionResult> TestFullAsync([FromBody] TestFullRequest request)
    {
        // 1. Mesajı DB'ye kaydet
        var message = await _messageService.CreateAsync(new Application.DTOs.Message.CreateMessageRequest(
            request.ConversationId,
            null, // PlatformMessageId
            request.Text,
            null, // File
            null, // FileType
            null, // StoryUrl
            "customer",
            null  // CreatedUserId
        ));

        // 2. SignalR push
        await _chatNotificationService.NotifyNewMessageAsync(
            request.ConversationId,
            new ChatMessageNotification(
                message.Id,
                request.ConversationId,
                message.MessageContent,
                message.File,
                message.Source,
                false,
                message.CreatedDate
            ));

        // 3. Conversation güncelleme bildirimi
        await _chatNotificationService.NotifyConversationUpdatedAsync(
            request.ConversationId,
            new ConversationUpdateNotification(
                request.ConversationId,
                request.Text,
                message.Id,
                message.CreatedDate,
                1
            ));

        return Ok(ApiResponse<object>.Success(new
        {
            Message = "Message saved and pushed!",
            MessageId = message.Id,
            ConversationId = request.ConversationId
        }));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // FACEBOOK WEBHOOK
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Facebook webhook doğrulama (GET).
    /// </summary>
    [HttpGet("facebook")]
    [AllowAnonymous]
    public IActionResult VerifyFacebook(
        [FromQuery(Name = "hub.mode")] string mode,
        [FromQuery(Name = "hub.verify_token")] string verifyToken,
        [FromQuery(Name = "hub.challenge")] string challenge)
    {
        // TODO: appsettings'ten verify token al
        const string expectedToken = "YOUR_VERIFY_TOKEN";

        if (mode == "subscribe" && verifyToken == expectedToken)
        {
            return Ok(challenge);
        }

        return Forbid();
    }

    /// <summary>
    /// Facebook Messenger webhook (POST) - Gelen mesajları işler.
    /// </summary>
    [HttpPost("facebook")]
    [AllowAnonymous]
    public async Task<IActionResult> ReceiveFacebookAsync([FromBody] FacebookWebhookPayload payload)
    {
        if (payload?.Entry == null) return Ok();

        foreach (var entry in payload.Entry)
        {
            foreach (var messaging in entry.Messaging ?? [])
            {
                if (messaging.Message == null) continue;

                // TODO: SocialMediaAccountId'yi Facebook Page ID'den bul
                // TODO: Conversation'ı bul veya oluştur

                var conversationId = Guid.Parse("72c17566-f4bb-4c88-bb00-0dcd86e41bee"); // Test için sabit

                // 1. Mesajı kaydet
                var message = await _messageService.CreateAsync(new Application.DTOs.Message.CreateMessageRequest(
                    conversationId,
                    messaging.Message.Mid, // PlatformMessageId
                    messaging.Message.Text,
                    null, // File
                    null, // FileType
                    null, // StoryUrl
                    "customer",
                    null  // CreatedUserId
                ));

                // 2. SignalR push
                await _chatNotificationService.NotifyNewMessageAsync(
                    conversationId,
                    new ChatMessageNotification(
                        message.Id,
                        conversationId,
                        message.MessageContent,
                        null,
                        "customer",
                        false,
                        message.CreatedDate
                    ));
            }
        }

        return Ok();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // WHATSAPP WEBHOOK
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// WhatsApp webhook doğrulama (GET).
    /// </summary>
    [HttpGet("whatsapp")]
    [AllowAnonymous]
    public IActionResult VerifyWhatsApp(
        [FromQuery(Name = "hub.mode")] string mode,
        [FromQuery(Name = "hub.verify_token")] string verifyToken,
        [FromQuery(Name = "hub.challenge")] string challenge)
    {
        const string expectedToken = "YOUR_VERIFY_TOKEN";

        if (mode == "subscribe" && verifyToken == expectedToken)
        {
            return Ok(challenge);
        }

        return Forbid();
    }

    /// <summary>
    /// WhatsApp Business API webhook (POST) - Gelen mesajları işler.
    /// </summary>
    [HttpPost("whatsapp")]
    [AllowAnonymous]
    public async Task<IActionResult> ReceiveWhatsAppAsync([FromBody] WhatsAppWebhookPayload payload)
    {
        // TODO: WhatsApp payload parsing ve mesaj kaydetme
        return Ok();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // INSTAGRAM WEBHOOK
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Instagram Direct webhook (POST).
    /// </summary>
    [HttpPost("instagram")]
    [AllowAnonymous]
    public async Task<IActionResult> ReceiveInstagramAsync([FromBody] object payload)
    {
        // TODO: Instagram payload parsing
        return Ok();
    }
}

// ══════════════════════════════════════════════════════════════════════════════
// REQUEST/RESPONSE DTOs
// ══════════════════════════════════════════════════════════════════════════════

public record TestPushRequest(Guid ConversationId, string Text);
public record TestFullRequest(Guid ConversationId, string Text);

// Facebook Webhook Payload
public class FacebookWebhookPayload
{
    public string? Object { get; set; }
    public List<FacebookEntry>? Entry { get; set; }
}

public class FacebookEntry
{
    public string? Id { get; set; }
    public long Time { get; set; }
    public List<FacebookMessaging>? Messaging { get; set; }
}

public class FacebookMessaging
{
    public FacebookParticipant? Sender { get; set; }
    public FacebookParticipant? Recipient { get; set; }
    public long Timestamp { get; set; }
    public FacebookMessage? Message { get; set; }
}

public class FacebookParticipant
{
    public string? Id { get; set; }
}

public class FacebookMessage
{
    public string? Mid { get; set; }
    public string? Text { get; set; }
}

// WhatsApp Webhook Payload
public class WhatsAppWebhookPayload
{
    public string? Object { get; set; }
    public List<WhatsAppEntry>? Entry { get; set; }
}

public class WhatsAppEntry
{
    public string? Id { get; set; }
    public List<WhatsAppChange>? Changes { get; set; }
}

public class WhatsAppChange
{
    public string? Field { get; set; }
    public WhatsAppValue? Value { get; set; }
}

public class WhatsAppValue
{
    public string? MessagingProduct { get; set; }
    public List<WhatsAppMessage>? Messages { get; set; }
}

public class WhatsAppMessage
{
    public string? Id { get; set; }
    public string? From { get; set; }
    public string? Type { get; set; }
    public WhatsAppTextMessage? Text { get; set; }
}

public class WhatsAppTextMessage
{
    public string? Body { get; set; }
}
