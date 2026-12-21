using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Application.Services.WhatsApp;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.WhatsApp;

/// <summary>
/// Meta'nın WhatsApp bildirimleri (object: whatsapp_business_account, field: messages). Kişinin mesajı yazışmaya eklenir,
/// tepkisi mesaja yazılır; giden mesajların durumundan "okundu" yazışmaya, "ulaşmadı" mesaja yazılır. Mesajın firması
/// bildirimdeki numara kimliğinden (metadata.phone_number_id) bulunur; bağlantı testi bu kimliği eklenti ayarına yazar.
/// Meta uygulaması Instagram'ınkiyle aynı olduğu için doğrulama anahtarı ve imza Instagram'ın bildirim servisine sorulur.
/// </summary>
public sealed class WhatsAppWebhookService(
    IInstagramWebhookService metaWebhook,
    IExtensionDefinitionRepository definitionRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    WhatsAppConversationWriter writer,
    ILogger<WhatsAppWebhookService> logger) : IWhatsAppWebhookService
{
    private const string ObjectName = "whatsapp_business_account";
    private const string MessagesField = "messages";

    /// <inheritdoc />
    public Task<bool> IsVerifyTokenValidAsync(string? verifyToken, CancellationToken cancellationToken = default)
        => metaWebhook.IsVerifyTokenValidAsync(verifyToken, cancellationToken);

    /// <inheritdoc />
    public Task<bool> IsSignatureValidAsync(byte[] body, string? signatureHeader, CancellationToken cancellationToken = default)
        => metaWebhook.IsSignatureValidAsync(body, signatureHeader, cancellationToken);

    /// <inheritdoc />
    public async Task ReceiveAsync(byte[] body, CancellationToken cancellationToken = default)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        if (WhatsAppGraphClient.ReadString(root, "object") != ObjectName)
            return;

        var changed = new HashSet<Guid>();
        foreach (var entry in Items(root, "entry"))
        foreach (var change in Items(entry, "changes"))
        {
            if (WhatsAppGraphClient.ReadString(change, "field") != MessagesField
                || !change.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Object)
                continue;

            var phoneNumberId = value.TryGetProperty("metadata", out var metadata) ? WhatsAppGraphClient.ReadString(metadata, "phone_number_id") : null;
            if (phoneNumberId is null)
                continue;

            var connections = await FindConnectionsAsync(phoneNumberId, cancellationToken);
            if (connections.Count == 0)
            {
                logger.LogWarning("WhatsApp bildirimi bağlı bir numaraya ait değil. PhoneNumberId={PhoneNumberId}", phoneNumberId);
                continue;
            }

            var names = Items(value, "contacts")
                .Select(c => (WaId: WhatsAppGraphClient.ReadString(c, "wa_id"),
                    Name: c.TryGetProperty("profile", out var profile) ? WhatsAppGraphClient.ReadString(profile, "name") : null))
                .Where(c => c.WaId is not null)
                .GroupBy(c => c.WaId!)
                .ToDictionary(g => g.Key, g => g.First().Name);

            foreach (var connection in connections)
            {
                foreach (var message in Items(value, "messages"))
                {
                    if (await ApplyMessageAsync(connection, phoneNumberId, message, names, cancellationToken) is { } id)
                        changed.Add(id);
                }

                foreach (var status in Items(value, "statuses"))
                {
                    if (ReadStatus(status) is { } read && await writer.ApplyStatusAsync(connection, read, cancellationToken) is { } id)
                        changed.Add(id);
                }
            }
        }

        writer.NotifyChanged(changed);
    }

    // ──────────────────────────────────────────────────────────────────────────────
    // Bildirimin okunması
    // ──────────────────────────────────────────────────────────────────────────────

    /// <summary>Kişinin mesajı ya da tepkisi; işlenmeyen tür (sistem bildirimi, karşılama isteği) atlanır.</summary>
    private async Task<Guid?> ApplyMessageAsync(
        WhatsAppConnection connection, string phoneNumberId, JsonElement message, IReadOnlyDictionary<string, string?> names, CancellationToken cancellationToken)
    {
        var messageId = WhatsAppGraphClient.ReadString(message, "id");
        var from = WhatsAppGraphClient.ReadString(message, "from");
        var type = WhatsAppGraphClient.ReadString(message, "type") ?? string.Empty;
        if (messageId is null || from is null)
            return null;

        if (type == "reaction")
        {
            var reaction = message.TryGetProperty("reaction", out var r) ? r : default;
            return WhatsAppGraphClient.ReadString(reaction, "message_id") is { } reactedId
                ? await writer.ApplyReactionAsync(connection, from, reactedId, WhatsAppGraphClient.ReadString(reaction, "emoji"), cancellationToken)
                : null;
        }

        if (ReadContent(message, type) is not { } content)
            return null;

        var attachments = content.Attachments.ToList();
        if (ReadReferral(message) is { } ad)
            attachments.Insert(0, ad);

        var replyTo = message.TryGetProperty("context", out var context) ? WhatsAppGraphClient.ReadString(context, "id") : null;
        var incoming = new WhatsAppIncomingMessage(messageId, from, names.GetValueOrDefault(from), content.Text, attachments, ReadDate(message))
        {
            ReplyToMessageId = replyTo,
        };
        return await writer.ApplyAsync(connection, phoneNumberId, incoming, cancellationToken);
    }

    private sealed record MessageContent(string Text, IReadOnlyList<WhatsAppIncomingAttachment> Attachments);

    /// <summary>
    /// Mesajın metni ve ekleri türüne göre: metin, medya (açıklamasıyla), konum, kişi kartı, düğme / liste seçimi (seçilenin yazısı
    /// mesaj olur), katalog siparişi. Tanınmayan tür içeriği verilmeyen mesaj olarak yazılır; sistem bildirimi atlanır (null).
    /// </summary>
    private static MessageContent? ReadContent(JsonElement message, string type)
    {
        var part = message.TryGetProperty(type, out var p) ? p : default;
        switch (type)
        {
            case "text":
                return new MessageContent(WhatsAppGraphClient.ReadString(part, "body") ?? string.Empty, []);

            case "image" or "video" or "audio" or "document" or "sticker":
            {
                var attachmentType = type switch
                {
                    "image" => WhatsAppCodes.AttachmentTypes.Image,
                    "video" => WhatsAppCodes.AttachmentTypes.Video,
                    "audio" => WhatsAppCodes.AttachmentTypes.Audio,
                    "sticker" => WhatsAppCodes.AttachmentTypes.Sticker,
                    _ => WhatsAppCodes.AttachmentTypes.File,
                };
                var mediaType = type switch
                {
                    "image" or "sticker" => "image",
                    "video" => "video",
                    "audio" => "audio",
                    _ => null,
                };
                var attachment = new WhatsAppAttachment(attachmentType) { Title = WhatsAppGraphClient.ReadString(part, "filename"), MediaType = mediaType };
                return new MessageContent(
                    WhatsAppGraphClient.ReadString(part, "caption") ?? string.Empty,
                    [new WhatsAppIncomingAttachment(attachment, WhatsAppGraphClient.ReadString(part, "id"), WhatsAppGraphClient.ReadString(part, "mime_type"))]);
            }

            case "location":
            {
                var latitude = ReadNumber(part, "latitude");
                var longitude = ReadNumber(part, "longitude");
                var title = string.Join(", ", new[] { WhatsAppGraphClient.ReadString(part, "name"), WhatsAppGraphClient.ReadString(part, "address") }
                    .Where(s => s is not null));
                var url = latitude is null || longitude is null ? null
                    : $"https://www.google.com/maps?q={latitude.Value.ToString(CultureInfo.InvariantCulture)},{longitude.Value.ToString(CultureInfo.InvariantCulture)}";
                return new MessageContent(string.Empty,
                    [new WhatsAppIncomingAttachment(new WhatsAppAttachment(WhatsAppCodes.AttachmentTypes.Location, url) { Title = title.Length > 0 ? title : null })]);
            }

            case "contacts":
            {
                var cards = Items(message, "contacts")
                    .Select(c => new WhatsAppIncomingAttachment(new WhatsAppAttachment(WhatsAppCodes.AttachmentTypes.Contact)
                    {
                        Title = c.TryGetProperty("name", out var name) ? WhatsAppGraphClient.ReadString(name, "formatted_name") : null,
                        Subtitle = Items(c, "phones").Select(phone => WhatsAppGraphClient.ReadString(phone, "phone")).FirstOrDefault(phone => phone is not null),
                    }))
                    .ToList();
                return cards.Count == 0 ? null : new MessageContent(string.Empty, cards);
            }

            case "interactive":
            {
                var kind = WhatsAppGraphClient.ReadString(part, "type");
                var reply = kind is not null && part.TryGetProperty(kind, out var r) ? r : default;
                var title = WhatsAppGraphClient.ReadString(reply, "title");
                return title is null ? null : new MessageContent(title, []);
            }

            case "button":
                return WhatsAppGraphClient.ReadString(part, "text") is { } buttonText ? new MessageContent(buttonText, []) : null;

            case "order":
                return new MessageContent(WhatsAppGraphClient.ReadString(part, "text") ?? string.Empty,
                    [new WhatsAppIncomingAttachment(new WhatsAppAttachment(WhatsAppCodes.AttachmentTypes.Order))]);

            case "system" or "request_welcome" or "ephemeral":
                return null;

            default:
                return new MessageContent(string.Empty, [new WhatsAppIncomingAttachment(new WhatsAppAttachment(WhatsAppCodes.AttachmentTypes.Unsupported))]);
        }
    }

    /// <summary>Kişi bir reklama ya da gönderiye tıklayıp yazdıysa (Click to WhatsApp) onun başlığı, görseli ve adresi.</summary>
    private static WhatsAppIncomingAttachment? ReadReferral(JsonElement message)
    {
        if (!message.TryGetProperty("referral", out var referral) || referral.ValueKind != JsonValueKind.Object)
            return null;

        var isVideo = WhatsAppGraphClient.ReadString(referral, "media_type") == "video";
        var mediaUrl = HttpsUrl(WhatsAppGraphClient.ReadString(referral, isVideo ? "video_url" : "image_url"))
            ?? HttpsUrl(WhatsAppGraphClient.ReadString(referral, "thumbnail_url"));
        return new WhatsAppIncomingAttachment(new WhatsAppAttachment(WhatsAppCodes.AttachmentTypes.Ad, mediaUrl)
        {
            Title = WhatsAppGraphClient.ReadString(referral, "headline") ?? WhatsAppGraphClient.ReadString(referral, "body"),
            Link = HttpsUrl(WhatsAppGraphClient.ReadString(referral, "source_url")),
            MediaType = mediaUrl is null ? null : isVideo && WhatsAppGraphClient.ReadString(referral, "video_url") is not null ? "video" : "image",
        });
    }

    /// <summary>Giden mesajın durumu; yalnız "read" ve "failed" işlenir (gönderildi / iletildi atlanır).</summary>
    private static WhatsAppMessageStatus? ReadStatus(JsonElement status)
    {
        var messageId = WhatsAppGraphClient.ReadString(status, "id");
        var recipient = WhatsAppGraphClient.ReadString(status, "recipient_id");
        var value = WhatsAppGraphClient.ReadString(status, "status");
        if (messageId is null || recipient is null)
            return null;

        return value switch
        {
            "read" => new WhatsAppMessageStatus(messageId, recipient, ReadDate(status), IsRead: true, FailureReason: null),
            "failed" => new WhatsAppMessageStatus(messageId, recipient, ReadDate(status), IsRead: false,
                FailureReason: Items(status, "errors").Select(ReadErrorText).FirstOrDefault(text => text is not null) ?? "Mesaj kişiye ulaşmadı."),
            _ => null,
        };
    }

    private static string? ReadErrorText(JsonElement error)
    {
        var message = WhatsAppGraphClient.ReadString(error, "message") ?? WhatsAppGraphClient.ReadString(error, "title");
        var details = error.TryGetProperty("error_data", out var data) ? WhatsAppGraphClient.ReadString(data, "details") : null;
        return details is null || details == message ? message : message is null ? details : $"{message} ({details})";
    }

    /// <summary>WhatsApp zamanı saniye cinsinden (metin) verir.</summary>
    private static DateTime ReadDate(JsonElement element)
        => long.TryParse(WhatsAppGraphClient.ReadString(element, "timestamp"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime
            : DateTime.UtcNow;

    private static double? ReadNumber(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : double.TryParse(WhatsAppGraphClient.ReadString(element, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static string? HttpsUrl(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? url : null;

    private static IEnumerable<JsonElement> Items(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray()
            : [];

    /// <summary>Numara kimliği bu olan, açık WhatsApp bağlantıları (aynı numara birden çok firmaya bağlanmış olabilir).</summary>
    private async Task<List<WhatsAppConnection>> FindConnectionsAsync(string phoneNumberId, CancellationToken cancellationToken)
    {
        var extensionId = await definitionRepository
            .GetWhere(d => d.Code.ToLower() == WhatsAppCodes.ProviderCode, tracking: false)
            .Select(d => (Guid?)d.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (extensionId is null)
            return [];

        var companyIds = await settingRepository
            .GetWhere(s => s.ExtensionId == extensionId && s.Key == WhatsAppCodes.SettingKeys.LinkedPhoneNumberId && s.Value == phoneNumberId, tracking: false)
            .Select(s => s.CompanyId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var connections = await companyExtensionRepository
            .GetWhere(ce => ce.ExtensionId == extensionId && ce.IsEnabled && companyIds.Contains(ce.CompanyId), tracking: false)
            .Select(ce => new { ce.CompanyId, ce.Id })
            .ToListAsync(cancellationToken);
        return connections.Select(c => new WhatsAppConnection(c.CompanyId, c.Id)).ToList();
    }
}
