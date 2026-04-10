using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Persistance.Concretes.Services.Instagram;

public class InstagramWebhookPayload
{
    [JsonPropertyName("object")]
    public string? Object { get; set; }

    [JsonPropertyName("entry")]
    public List<InstagramWebhookEntry>? Entry { get; set; }
}

public class InstagramWebhookEntry
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("time")]
    public long Time { get; set; }

    [JsonPropertyName("messaging")]
    public List<InstagramWebhookMessaging>? Messaging { get; set; }
}

public class InstagramWebhookMessaging
{
    [JsonPropertyName("sender")]
    public InstagramWebhookParticipant? Sender { get; set; }

    [JsonPropertyName("recipient")]
    public InstagramWebhookParticipant? Recipient { get; set; }

    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    [JsonPropertyName("message")]
    public InstagramWebhookMessage? Message { get; set; }
}

public class InstagramWebhookParticipant
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

public class InstagramWebhookMessage
{
    [JsonPropertyName("mid")]
    public string? Mid { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("attachments")]
    public List<InstagramWebhookAttachment>? Attachments { get; set; }
}

public class InstagramWebhookAttachment
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("payload")]
    public InstagramWebhookAttachmentPayload? Payload { get; set; }
}

public class InstagramWebhookAttachmentPayload
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("ig_post_media_id")]
    public string? IgPostMediaId { get; set; }
}
