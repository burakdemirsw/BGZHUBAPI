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
    private readonly IWebhookService _webhookService;
    private readonly IChatNotificationService _chatNotificationService;
    private readonly IAiChatService _aiChatService;

    public WebhookController(
        IWebhookService webhookService,
        IChatNotificationService chatNotificationService,
        IAiChatService aiChatService)
    {
        _webhookService = webhookService;
        _chatNotificationService = chatNotificationService;
        _aiChatService = aiChatService;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // TEST ENDPOINT'LERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// AI Chat testi - OpenAI'a mesaj gönderir ve yanıt alır.
    /// Promptları companyId'ye göre çeker, chat geçmişini conversationId'ye göre alır.
    /// </summary>
    [HttpPost("test/ai-chat")]
    [Authorize(AuthenticationSchemes = "Admin")]
    public async Task<ActionResult<ApiResponse<AiChatResponse>>> TestAiChatAsync([FromBody] TestAiChatRequest request)
    {
        var response = await _aiChatService.SendMessageAsync(new AiChatRequest(
            request.ConversationId,
            request.CompanyId,
            request.Message,
            request.UserId,
            File: request.File,
            FileType: request.FileType
        ));

        if (!response.Success)
        {
            return Ok(ApiResponse<AiChatResponse>.Fail(response.Error ?? "AI Chat hatası", 400));
        }

        //// Kullanıcı mesajı için SignalR push
        //if (response.UserMessageId.HasValue)
        //{
        //    await _chatNotificationService.NotifyNewMessageAsync(
        //        request.ConversationId,
        //        new ChatMessageNotification(
        //            response.UserMessageId.Value,
        //            request.ConversationId,
        //            request.Message,
        //            null,
        //            "user",
        //            false,
        //            DateTime.UtcNow
        //        ));
        //}

        // AI yanıtı için SignalR push
        if (response.AssistantMessageId.HasValue)
        {
            await _chatNotificationService.NotifyNewMessageAsync(
                request.ConversationId,
                new ChatMessageNotification(
                    response.AssistantMessageId.Value,
                    request.ConversationId,
                    response.Response,
                    null,
                    "assistant",
                    false,
                    DateTime.UtcNow
                ));
        }

        return Ok(ApiResponse<AiChatResponse>.Success(response));
    }

    /// <summary>
    /// SignalR push testi - Sadece bildirim gönderir, DB'ye kaydetmez.
    /// </summary>
    [HttpPost("test/push")]
    [Authorize(AuthenticationSchemes = "Admin")]
    public async Task<ActionResult<ApiResponse<object>>> TestPushAsync([FromBody] TestPushRequest request)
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
    /// Tam akış testi - Customer, Conversation, Message oluşturur ve SignalR push gönderir.
    /// </summary>
    [HttpPost("test/full")]
    [Authorize(AuthenticationSchemes = "Admin")]
    public async Task<ActionResult<ApiResponse<IncomingMessageResult>>> TestFullAsync([FromBody] TestIncomingMessageRequest request)
    {
        // Mesajları dönüştür
        var messages = request.Messages?.Select(m => new IncomingMessageItem(
            PlatformMessageId: Guid.NewGuid().ToString(),
            MessageText: m.MessageText,
            FileUrl: m.FileUrl,
            FileType: m.FileType,
            StoryUrl: m.StoryUrl
        )).ToList();

        // İletişim bilgilerini dönüştür
        var contacts = request.Contacts?.Select(c => new IncomingContactItem(
            ContactTypeId: c.ContactTypeId,
            Value: c.Value,
            IsDefault: c.IsDefault
        )).ToList();

        // Adresi dönüştür
        IncomingAddressItem? address = request.Address is not null
            ? new IncomingAddressItem(
                AddressLine: request.Address.AddressLine,
                CityName: request.Address.CityName,
                DistrictName: request.Address.DistrictName,
                CountryName: request.Address.CountryName,
                PostalCode: request.Address.PostalCode,
                IsDefault: request.Address.IsDefault)
            : null;

        // 1. Mesajları işle (Customer, Conversation, Messages oluştur)
        var result = await _webhookService.ProcessIncomingMessageAsync(new IncomingMessageRequest(
            UserIntegrationUserSocialMediaAccountId: request.UserIntegrationUserSocialMediaAccountId,
            SocialMediaAccountId: request.SocialMediaAccountId,
            CompanyId: request.CompanyId,
            CustomerPlatformAccountId: request.CustomerPlatformAccountId,
            CustomerPlatformUsername: request.CustomerPlatformUsername,
            CustomerPlatformName: request.CustomerPlatformName,
            FirstName: request.FirstName,
            LastName: request.LastName,
            Description: request.Description,
            LangCode: request.LangCode ?? "tr",
            Messages: messages,
            Contacts: contacts,
            Address: address,
            UserId: request.UserId
        ));

        // 2. Her mesaj için SignalR push
        if (request.Messages is { Count: > 0 })
        {
            for (var i = 0; i < result.MessageIds.Count; i++)
            {
                var messageId = result.MessageIds[i];
                var messageItem = request.Messages[i];

                await _chatNotificationService.NotifyNewMessageAsync(
                    result.ConversationId,
                    new ChatMessageNotification(
                        messageId,
                        result.ConversationId,
                        messageItem.MessageText,
                        messageItem.FileUrl,
                        "customer",
                        false,
                        result.CreatedDate
                    ));
            }
        }

        // 3. Yeni conversation ise bildir
        if (result.IsNewConversation)
        {
            await _chatNotificationService.NotifyNewConversationAsync(
                request.UserIntegrationUserSocialMediaAccountId ?? Guid.Empty,
                new NewConversationNotification(
                    result.ConversationId,
                    request.UserIntegrationUserSocialMediaAccountId,
                    request.CustomerPlatformName,
                    request.CustomerPlatformUsername,
                    result.CreatedDate
                ));
        }

        return Ok(ApiResponse<IncomingMessageResult>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // GENERIC INCOMING MESSAGE
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Platform bağımsız gelen mesaj endpoint'i.
    /// Customer, Conversation, Message, CustomerDescription, CustomerContact, CustomerAddress oluşturur.
    /// </summary>
    [HttpPost("incoming")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IncomingMessageResult>>> ProcessIncomingAsync([FromBody] IncomingMessageRequest request)
    {
        // 1. Mesajları işle
        var result = await _webhookService.ProcessIncomingMessageAsync(request);

        // 2. Her mesaj için SignalR push
        if (request.Messages is { Count: > 0 })
        {
            for (var i = 0; i < result.MessageIds.Count; i++)
            {
                var messageId = result.MessageIds[i];
                var messageItem = request.Messages[i];

                await _chatNotificationService.NotifyNewMessageAsync(
                    result.ConversationId,
                    new ChatMessageNotification(
                        messageId,
                        result.ConversationId,
                        messageItem.MessageText,
                        messageItem.FileUrl,
                        "customer",
                        false,
                        result.CreatedDate
                    ));
            }
        }

        // 3. Yeni conversation ise bildir
        if (result.IsNewConversation)
        {
            await _chatNotificationService.NotifyNewConversationAsync(
                request.UserIntegrationUserSocialMediaAccountId ?? Guid.Empty,
                new NewConversationNotification(
                    result.ConversationId,
                    request.UserIntegrationUserSocialMediaAccountId,
                    request.CustomerPlatformName,
                    request.CustomerPlatformUsername,
                    result.CreatedDate
                ));
        }

        return Ok(ApiResponse<IncomingMessageResult>.Success(result));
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
    public async Task<ActionResult<ApiResponse<object>>> ReceiveFacebookAsync([FromBody] FacebookWebhookPayload payload)
    {
        // TODO: Facebook payload'ı IncomingMessageRequest'e dönüştür ve ProcessIncomingAsync çağır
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
    public async Task<ActionResult<ApiResponse<object>>> ReceiveWhatsAppAsync([FromBody] WhatsAppWebhookPayload payload)
    {
        // TODO: WhatsApp payload'ı IncomingMessageRequest'e dönüştür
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
    public async Task<ActionResult<ApiResponse<object>>> ReceiveInstagramAsync([FromBody] object payload)
    {
        // TODO: Instagram payload parsing
        return Ok();
    }
}

// ══════════════════════════════════════════════════════════════════════════════
// REQUEST/RESPONSE DTOs
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// AI Chat test isteği.
/// </summary>
public record TestAiChatRequest(
    Guid ConversationId,
    Guid CompanyId,
    string Message,
    Guid? UserId = null,
    string? File = null,
    string? FileType = null
);

public record TestPushRequest(Guid ConversationId, string Text);

/// <summary>
/// Test için gelen mesaj isteği.
/// </summary>
public record TestIncomingMessageRequest(
    Guid? UserIntegrationUserSocialMediaAccountId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string CustomerPlatformAccountId,
    string CustomerPlatformUsername,
    string CustomerPlatformName,
    string? FirstName,
    string? LastName,
    string? Description,
    string? LangCode,
    List<TestMessageItem>? Messages,
    List<TestContactItem>? Contacts,
    TestAddressItem? Address,
    Guid UserId
);

/// <summary>
/// Test mesaj bilgisi.
/// </summary>
public record TestMessageItem(
    string? MessageText,
    string? FileUrl,
    string? FileType,
    string? StoryUrl
);

/// <summary>
/// Test iletişim bilgisi.
/// </summary>
public record TestContactItem(
    Guid ContactTypeId,
    string Value,
    bool IsDefault = false
);

/// <summary>
/// Test adres bilgisi.
/// </summary>
public record TestAddressItem(
    string? AddressLine,
    string? CityName,
    string? DistrictName,
    string? CountryName,
    string? PostalCode,
    bool IsDefault = true
);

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
