using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>
/// Meta'nın Instagram bildirimleri. Gelen mesaj (kişinin yazdığı) ve giden mesaj (is_echo: hesabın yazdığı; Instagram
/// uygulamasından ya da Sohbetler'den) yazışmaya eklenir, geri alınan mesaj silinir. Mesajın firması bildirimdeki hesap
/// kimliğinden (entry.id) bulunur; bağlantı testi bu kimliği eklenti ayarına yazar. Kişinin tepkisi ve düzenlediği metin
/// mesaja yazılır, düğmeye basması (postback) mesaj olur; okundu bilgisi atlanır.
/// Yazma <see cref="InstagramConversationWriter"/>'dadır (Instagram'dan okuma da onu kullanır).
/// </summary>
public sealed class InstagramWebhookService(
    IOptionsMonitor<InstagramOptions> options,
    IInstagramAppSettingRepository appSettingRepository,
    IMemoryCache cache,
    IExtensionDefinitionRepository definitionRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    InstagramConversationWriter writer,
    ILogger<InstagramWebhookService> logger) : IInstagramWebhookService
{
    private const string SignaturePrefix = "sha256=";
    private const string AppSettingsCacheKey = "instagram:app-settings";
    private static readonly TimeSpan AppSettingsCacheDuration = TimeSpan.FromMinutes(1);

    /// <inheritdoc />
    public async Task<bool> IsVerifyTokenValidAsync(string? verifyToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(verifyToken)) return false;

        var expected = (await GetAppSettingsAsync(cancellationToken)).VerifyToken;
        return !string.IsNullOrEmpty(expected)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(verifyToken));
    }

    /// <inheritdoc />
    public async Task<bool> IsSignatureValidAsync(byte[] body, string? signatureHeader, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith(SignaturePrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        byte[] signature;
        try
        {
            signature = Convert.FromHexString(signatureHeader[SignaturePrefix.Length..].Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        return (await GetAppSettingsAsync(cancellationToken)).Secrets
            .Any(secret => CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body), signature));
    }

    /// <summary>
    /// Doğrulama anahtarı ve gizli anahtarlar: appsettings → "Instagram"; boş bırakılan değer dbo.InstagramAppSettings'ten gelir
    /// (gizli anahtarlar ikisinden birleşir). Tablo bir dakika önbellekte tutulur, değişiklik en geç bir dakikada geçerli olur.
    /// </summary>
    private async Task<(string? VerifyToken, string[] Secrets)> GetAppSettingsAsync(CancellationToken cancellationToken)
    {
        var stored = await cache.GetOrCreateAsync(AppSettingsCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = AppSettingsCacheDuration;
            return await appSettingRepository.GetAll(false)
                .OrderByDescending(setting => setting.UpdatedDate)
                .Select(setting => new StoredAppSettings(setting.WebhookVerifyToken, setting.AppSecrets))
                .FirstOrDefaultAsync(cancellationToken);
        });

        var current = options.CurrentValue;
        var verifyToken = string.IsNullOrWhiteSpace(current.WebhookVerifyToken) ? stored?.VerifyToken?.Trim() : current.WebhookVerifyToken;
        var secrets = current.AppSecrets
            .Concat((stored?.Secrets ?? string.Empty).Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries))
            .Select(secret => secret.Trim())
            .Where(secret => secret.Length > 0)
            .Distinct()
            .ToArray();
        return (verifyToken, secrets);
    }

    private sealed record StoredAppSettings(string? VerifyToken, string? Secrets);

    /// <inheritdoc />
    public async Task ReceiveAsync(byte[] body, CancellationToken cancellationToken = default)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        if (InstagramGraphClient.ReadString(root, "object") != "instagram"
            || !root.TryGetProperty("entry", out var entries) || entries.ValueKind != JsonValueKind.Array)
            return;

        var changed = new HashSet<Guid>();
        foreach (var entry in entries.EnumerateArray())
        {
            var accountId = InstagramGraphClient.ReadString(entry, "id");
            if (accountId is null || !entry.TryGetProperty("messaging", out var events) || events.ValueKind != JsonValueKind.Array)
                continue;

            var connections = await FindConnectionsAsync(accountId, cancellationToken);
            if (connections.Count == 0)
            {
                logger.LogWarning("Instagram bildirimi bağlı bir hesaba ait değil. AccountId={AccountId}", accountId);
                continue;
            }

            foreach (var connection in connections)
            foreach (var messagingEvent in events.EnumerateArray())
            {
                Guid? conversationId = null;
                if (ReadMessage(messagingEvent, accountId) is { } message)
                    conversationId = await writer.ApplyAsync(connection, accountId, message, cancellationToken);
                else if (ReadChange(messagingEvent, accountId) is { } change)
                    conversationId = await writer.ApplyChangeAsync(connection, change, cancellationToken);

                if (conversationId is { } id)
                    changed.Add(id);
            }
        }

        writer.NotifyChanged(changed);
    }

    // ──────────────────────────────────────────────────────────────────────────────
    // Bildirimin okunması
    // ──────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Mesaj: kişinin ya da hesabın yazdığı (is_echo), ya da kişinin bir düğmeye / buz kırıcı soruya basması (postback; düğmenin
    /// yazısı mesaj olur). Mesaj olayı değilse (okundu, tepki, düzenleme) null.
    /// </summary>
    private static InstagramIncomingMessage? ReadMessage(JsonElement messagingEvent, string accountId)
    {
        var isPostback = !messagingEvent.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object;
        if (isPostback && (!messagingEvent.TryGetProperty("postback", out message) || message.ValueKind != JsonValueKind.Object))
            return null;

        var messageId = InstagramGraphClient.ReadString(message, "mid");
        var (customerId, isSenderAccount) = ReadParties(messagingEvent, accountId);
        var isFromAccount = IsTrue(message, "is_echo") || isSenderAccount;
        if (isFromAccount)
            customerId = messagingEvent.TryGetProperty("recipient", out var recipient) ? InstagramGraphClient.ReadString(recipient, "id") : null;
        if (messageId is null || customerId is null || customerId == accountId)
            return null;

        // Geri alınan mesaj metinsiz gelir; yazışmadan silinir.
        if (!isPostback && IsTrue(message, "is_deleted"))
            return new InstagramIncomingMessage(messageId, customerId, isFromAccount, IsDeleted: true, string.Empty, [], ReadDate(messagingEvent));

        var text = InstagramGraphClient.ReadString(message, isPostback ? "title" : "text") ?? string.Empty;
        var attachments = isPostback ? new List<InstagramAttachment>() : ReadAttachments(message);

        string? replyToMessageId = null;
        if (message.TryGetProperty("reply_to", out var replyTo) && replyTo.ValueKind == JsonValueKind.Object)
        {
            if (replyTo.TryGetProperty("story", out var story))
                attachments.Insert(0, new InstagramAttachment(InstagramCodes.AttachmentTypes.StoryReply,
                    InstagramGraphClient.HttpUrl(InstagramGraphClient.ReadString(story, "url"))));
            else
                replyToMessageId = InstagramGraphClient.ReadString(replyTo, "mid");
        }

        // Reklama tıklayıp yazan kişi: reklamın başlığı ve görseli mesajın başında gösterilir.
        if (message.TryGetProperty("referral", out var referral) && InstagramGraphClient.ReadString(referral, "source") == "ADS")
        {
            var ad = referral.TryGetProperty("ads_context_data", out var context) ? context : default;
            var videoUrl = InstagramGraphClient.HttpUrl(InstagramGraphClient.ReadString(ad, "video_url"));
            attachments.Insert(0, new InstagramAttachment(InstagramCodes.AttachmentTypes.Ad,
                videoUrl ?? InstagramGraphClient.HttpUrl(InstagramGraphClient.ReadString(ad, "photo_url")))
            {
                Title = InstagramGraphClient.ReadString(ad, "ad_title"),
                MediaType = videoUrl is null ? "image" : "video",
            });
        }

        if (text.Length == 0 && attachments.Count == 0)
        {
            if (!IsTrue(message, "is_unsupported"))
                return null;
            attachments.Add(new InstagramAttachment(InstagramCodes.AttachmentTypes.Unsupported));
        }

        return new InstagramIncomingMessage(messageId, customerId, isFromAccount, IsDeleted: false, text, attachments, ReadDate(messagingEvent))
        {
            ReplyToMessageId = replyToMessageId,
        };
    }

    /// <summary>Kişinin tepkisi (react / unreact) ya da düzenlediği mesaj; başka olaysa null.</summary>
    private static InstagramMessageChange? ReadChange(JsonElement messagingEvent, string accountId)
    {
        var (customerId, isSenderAccount) = ReadParties(messagingEvent, accountId);
        if (customerId is null || isSenderAccount)
            return null;

        if (messagingEvent.TryGetProperty("reaction", out var reaction) && InstagramGraphClient.ReadString(reaction, "mid") is { } reactedId)
        {
            var emoji = InstagramGraphClient.ReadString(reaction, "action") == "unreact" ? null : InstagramGraphClient.ReadString(reaction, "emoji");
            return new InstagramMessageChange(reactedId, customerId, Reaction: emoji ?? string.Empty);
        }

        if (messagingEvent.TryGetProperty("message_edit", out var edit) && InstagramGraphClient.ReadString(edit, "mid") is { } editedId
            && InstagramGraphClient.ReadString(edit, "text") is { } text)
            return new InstagramMessageChange(editedId, customerId, EditedText: text);

        return null;
    }

    /// <summary>Gönderenin kimliği ve hesabın kendisi olup olmadığı.</summary>
    private static (string? SenderId, bool IsAccount) ReadParties(JsonElement messagingEvent, string accountId)
    {
        var senderId = messagingEvent.TryGetProperty("sender", out var sender) ? InstagramGraphClient.ReadString(sender, "id") : null;
        return (senderId, senderId == accountId);
    }

    /// <summary>
    /// Bildirimdeki ekler. Instagram eski "share" ile yeni "ig_post"u bir süre birlikte gönderdi: aynı gönderi bir kez yazılır.
    /// Bir kez görüntülenen medya "ephemeral" gelir, adresi yoktur.
    /// </summary>
    private static List<InstagramAttachment> ReadAttachments(JsonElement message)
    {
        var result = new List<InstagramAttachment>();
        if (!message.TryGetProperty("attachments", out var attachments) || attachments.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var item in attachments.EnumerateArray())
        {
            if (InstagramGraphClient.ReadString(item, "type") is not { } rawType)
                continue;

            var type = InstagramAttachment.Normalize(rawType);
            if (type == InstagramCodes.AttachmentTypes.Post && result.Any(a => a.Type == InstagramCodes.AttachmentTypes.Post))
                continue;
            var payload = item.TryGetProperty("payload", out var p) ? p : default;
            result.Add(new InstagramAttachment(type, InstagramGraphClient.HttpUrl(InstagramGraphClient.ReadString(payload, "url")))
            {
                Title = InstagramGraphClient.ReadString(payload, "title"),
                MediaType = type switch
                {
                    InstagramCodes.AttachmentTypes.Image or InstagramCodes.AttachmentTypes.Sticker or InstagramCodes.AttachmentTypes.AnimatedImage => "image",
                    InstagramCodes.AttachmentTypes.Video or InstagramCodes.AttachmentTypes.Reel => "video",
                    _ => null,
                },
            });
        }

        return result;
    }

    private static DateTime ReadDate(JsonElement messagingEvent)
        => messagingEvent.TryGetProperty("timestamp", out var timestamp) && timestamp.TryGetInt64(out var milliseconds)
            ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime
            : DateTime.UtcNow;

    private static bool IsTrue(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    /// <summary>Hesap kimliği bu olan, açık Instagram bağlantıları (aynı hesap birden çok firmaya bağlanmış olabilir).</summary>
    private async Task<List<InstagramConnection>> FindConnectionsAsync(string accountId, CancellationToken cancellationToken)
    {
        var extensionId = await definitionRepository
            .GetWhere(d => d.Code.ToLower() == InstagramCodes.ProviderCode, tracking: false)
            .Select(d => (Guid?)d.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (extensionId is null)
            return [];

        var companyIds = await settingRepository
            .GetWhere(s => s.ExtensionId == extensionId && s.Key == InstagramCodes.SettingKeys.AccountId && s.Value == accountId, tracking: false)
            .Select(s => s.CompanyId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var connections = await companyExtensionRepository
            .GetWhere(ce => ce.ExtensionId == extensionId && ce.IsEnabled && companyIds.Contains(ce.CompanyId), tracking: false)
            .Select(ce => new { ce.CompanyId, ce.Id })
            .ToListAsync(cancellationToken);
        return connections.Select(c => new InstagramConnection(c.CompanyId, c.Id)).ToList();
    }
}
