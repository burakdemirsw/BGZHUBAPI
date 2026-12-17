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
/// kimliğinden (entry.id) bulunur; bağlantı testi bu kimliği eklenti ayarına yazar. Okundu, tepki gibi olaylar atlanır.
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
                if (ReadMessage(messagingEvent, accountId) is { } message
                    && await writer.ApplyAsync(connection, accountId, message, cancellationToken) is { } conversationId)
                    changed.Add(conversationId);
            }
        }

        writer.NotifyChanged(changed);
    }

    // ──────────────────────────────────────────────────────────────────────────────
    // Bildirimin okunması
    // ──────────────────────────────────────────────────────────────────────────────

    /// <summary>Mesaj olayı değilse (okundu, tepki, düzenleme) null.</summary>
    private static InstagramIncomingMessage? ReadMessage(JsonElement messagingEvent, string accountId)
    {
        if (!messagingEvent.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object)
            return null;

        var messageId = InstagramGraphClient.ReadString(message, "mid");
        var senderId = messagingEvent.TryGetProperty("sender", out var sender) ? InstagramGraphClient.ReadString(sender, "id") : null;
        var recipientId = messagingEvent.TryGetProperty("recipient", out var recipient) ? InstagramGraphClient.ReadString(recipient, "id") : null;
        var isFromAccount = IsTrue(message, "is_echo") || senderId == accountId;
        var customerId = isFromAccount ? recipientId : senderId;
        if (messageId is null || customerId is null || customerId == accountId)
            return null;

        string? attachmentType = null, attachmentUrl = null;
        if (message.TryGetProperty("attachments", out var attachments) && attachments.ValueKind == JsonValueKind.Array)
        {
            var first = attachments.EnumerateArray().FirstOrDefault();
            if (first.ValueKind == JsonValueKind.Object)
            {
                attachmentType = InstagramGraphClient.ReadString(first, "type");
                attachmentUrl = first.TryGetProperty("payload", out var payload) ? InstagramGraphClient.ReadString(payload, "url") : null;
            }
        }

        var text = InstagramGraphClient.ReadString(message, "text") ?? string.Empty;
        if (text.Length == 0 && attachmentType is null && IsTrue(message, "is_unsupported"))
            text = InstagramConversationWriter.UnsupportedMessageText;

        var sentDate = messagingEvent.TryGetProperty("timestamp", out var timestamp) && timestamp.TryGetInt64(out var milliseconds)
            ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime
            : DateTime.UtcNow;

        return new InstagramIncomingMessage(
            messageId, customerId, isFromAccount, IsTrue(message, "is_deleted"), text, attachmentType, attachmentUrl, sentDate);
    }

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
