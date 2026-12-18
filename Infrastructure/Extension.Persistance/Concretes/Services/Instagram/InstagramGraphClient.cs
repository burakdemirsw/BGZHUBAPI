using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Services.Instagram;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>Instagram hesabının kendi bilgisi: user_id bildirimlerdeki hesap kimliğidir.</summary>
public sealed record InstagramAccountProfile(string UserId, string? Username, string? Name);

/// <summary>Hesabın bir yazışması: kimliği ve son değiştiği an (UTC).</summary>
public sealed record InstagramThreadSummary(string Id, DateTime UpdatedDate);

/// <summary>
/// Yazışmanın bir mesajı, Instagram'dan okunduğu hâliyle. FromId yazanın kimliğidir (firmanın hesabıysa hesap kimliği, kişiyse
/// IGSID), ToId ilk alıcınınki.
/// </summary>
public sealed record InstagramThreadMessage(
    string Id, DateTime CreatedDate, string? FromId, string? ToId, string Text, string? AttachmentType, string? AttachmentUrl, bool IsUnsupported);

/// <summary>
/// Instagram Graph API: hesap bilgisi, mesaj bildirimi aboneliği, kişi bilgisi ve mesaj gönderme. İki tür erişim anahtarı
/// kabul edilir: Instagram ile girişin anahtarı ("IG…", graph.instagram.com, /me hesabın kendisidir) ve Meta'nın birleşik
/// girişinden (Unified login) gelen iş entegrasyonu anahtarı ("EAA…", graph.facebook.com, /me sistem kullanıcısıdır; hesap
/// kimliği /me/assigned_instagram_accounts'tan okunur). Erişim anahtarı adrese değil Authorization başlığına yazılır, istek
/// kayıtlarına düşmez. Instagram'ın hata mesajı <see cref="InstagramErrors.RequestFailed"/> ile müşteriye gösterilir.
/// </summary>
public sealed class InstagramGraphClient(IHttpClientFactory httpClientFactory, IOptionsMonitor<InstagramOptions> options)
{
    private const string InstagramLoginHost = "https://graph.instagram.com";
    private const string UnifiedLoginHost = "https://graph.facebook.com";
    private const string HttpClientName = "extension-http-logger";

    /// <summary>
    /// Anahtarın bağlı olduğu Instagram hesabı. Birleşik girişte bir anahtar birden çok hesabı kapsayabilir; ilki bağlanır.
    /// </summary>
    public async Task<InstagramAccountProfile> GetAccountAsync(string accessToken, CancellationToken cancellationToken)
    {
        if (IsInstagramLoginToken(accessToken))
        {
            using var document = await SendAsync(HttpMethod.Get, "me?fields=user_id,username,name", accessToken, null, cancellationToken);
            var root = document.RootElement;
            var userId = ReadString(root, "user_id") ?? throw InstagramErrors.RequestFailed("Hesap kimliği okunamadı.");
            return new InstagramAccountProfile(userId, ReadString(root, "username"), ReadString(root, "name"));
        }

        using var accounts = await SendAsync(HttpMethod.Get, "me/assigned_instagram_accounts?fields=id,username,name", accessToken, null, cancellationToken);
        var first = accounts.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0
            ? data[0]
            : default;
        var accountId = ReadString(first, "id")
            ?? throw InstagramErrors.RequestFailed("Anahtar hiçbir Instagram hesabına erişemiyor. Meta'da anahtarı oluştururken hesabı seçin.");
        return new InstagramAccountProfile(accountId, ReadString(first, "username"), ReadString(first, "name"));
    }

    /// <summary>
    /// "Instagram ile bağlan" penceresinden dönen kodu erişim anahtarına çevirir (graph.facebook.com oauth/access_token).
    /// Gizli anahtar ve kod adrese değil form gövdesine yazılır ve istek kayıt tutmayan istemciyle gider: Eklenti İstek
    /// Logları gövdeyi de yazar. <paramref name="redirectUri"/> pencereye verilen adresle birebir aynı olmalıdır.
    /// </summary>
    public async Task<string> ExchangeLoginCodeAsync(
        string appId, string appSecret, string redirectUri, string code, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{UnifiedLoginHost}/{options.CurrentValue.GraphApiVersion}/oauth/access_token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = appId,
                ["client_secret"] = appSecret,
                ["redirect_uri"] = redirectUri,
                ["code"] = code,
            }),
        };

        var client = httpClientFactory.CreateClient();
        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(string.IsNullOrWhiteSpace(content) ? "{}" : content);
        }
        catch (JsonException)
        {
            throw InstagramErrors.RequestFailed($"Beklenmeyen yanıt (HTTP {(int)response.StatusCode}).");
        }

        using (document)
        {
            if (response.IsSuccessStatusCode && ReadString(document.RootElement, "access_token") is { } accessToken)
                return accessToken;

            var message = document.RootElement.TryGetProperty("error", out var error) ? ReadString(error, "message") : null;
            throw InstagramErrors.RequestFailed(message ?? $"HTTP {(int)response.StatusCode}");
        }
    }

    /// <summary>Hesaba gelen mesajların bildirimini (webhook) bu uygulamaya açar; tekrar çağrılması zararsızdır.</summary>
    public async Task SubscribeToMessagesAsync(string accessToken, string accountId, CancellationToken cancellationToken)
    {
        var account = IsInstagramLoginToken(accessToken) ? "me" : Uri.EscapeDataString(accountId);
        using var document = await SendAsync(HttpMethod.Post, $"{account}/subscribed_apps?subscribed_fields=messages", accessToken, null, cancellationToken);
        if (document.RootElement.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False)
            throw InstagramErrors.RequestFailed("Mesaj bildirimlerine abone olunamadı.");
    }

    /// <summary>Mesaj yazan kişinin kullanıcı adı ve adı (kişi hesaba yazdıysa okunabilir).</summary>
    public async Task<(string? Username, string? Name)> GetUserAsync(string accessToken, string userId, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Get, $"{Uri.EscapeDataString(userId)}?fields=username,name", accessToken, null, cancellationToken);
        return (ReadString(document.RootElement, "username"), ReadString(document.RootElement, "name"));
    }

    /// <summary>Kişiye metin mesajı gönderir; Instagram'daki mesaj kimliğini döner.</summary>
    public async Task<string> SendTextAsync(string accessToken, string accountId, string recipientId, string text, CancellationToken cancellationToken)
    {
        var body = new { recipient = new { id = recipientId }, message = new { text } };
        using var document = await SendAsync(HttpMethod.Post, $"{Uri.EscapeDataString(accountId)}/messages", accessToken, body, cancellationToken);
        return ReadString(document.RootElement, "message_id") ?? throw InstagramErrors.RequestFailed("Mesaj kimliği dönmedi.");
    }

    /// <summary>
    /// Kişiye yana kayan görselli kartlar (generic template) gönderir; Instagram'daki mesaj kimliğini döner. Kartta başlık zorunludur,
    /// boş alanlar isteğe yazılmaz (Instagram boş değeri reddeder). Bağlantısı olan kartın kendisine dokunmak da bağlantıyı açar.
    /// </summary>
    public async Task<string> SendGenericTemplateAsync(
        string accessToken, string accountId, string recipientId, IReadOnlyList<InstagramCard> cards, CancellationToken cancellationToken)
    {
        var elements = cards.Take(InstagramCodes.TemplateLimits.MaxElements).Select(ToElement).ToList();
        if (elements.Count == 0)
            throw InstagramErrors.RequestFailed("Gönderilecek kart yok.");

        var body = new
        {
            recipient = new { id = recipientId },
            message = new
            {
                attachment = new
                {
                    type = "template",
                    payload = new { template_type = "generic", elements },
                },
            },
        };
        using var document = await SendAsync(HttpMethod.Post, $"{Uri.EscapeDataString(accountId)}/messages", accessToken, body, cancellationToken);
        return ReadString(document.RootElement, "message_id") ?? throw InstagramErrors.RequestFailed("Mesaj kimliği dönmedi.");
    }

    /// <summary>
    /// Kişiye görsel gönderir (Instagram görseli adresinden indirir; adres herkese açık olmalıdır); Instagram'daki mesaj kimliğini döner.
    /// Görselin altına yazı eklenemez, yazı ayrı mesajla gider.
    /// </summary>
    public async Task<string> SendImageAsync(string accessToken, string accountId, string recipientId, string imageUrl, CancellationToken cancellationToken)
    {
        if (!IsHttpUrl(imageUrl))
            throw InstagramErrors.RequestFailed("Görselin adresi geçersiz.");

        var body = new
        {
            recipient = new { id = recipientId },
            message = new { attachment = new { type = "image", payload = new { url = imageUrl } } },
        };
        using var document = await SendAsync(HttpMethod.Post, $"{Uri.EscapeDataString(accountId)}/messages", accessToken, body, cancellationToken);
        return ReadString(document.RootElement, "message_id") ?? throw InstagramErrors.RequestFailed("Mesaj kimliği dönmedi.");
    }

    /// <summary>
    /// Kişiye metin ve altında hızlı cevap düğmeleri gönderir; Instagram'daki mesaj kimliğini döner. Düğmeye basılınca yazısı kişinin
    /// mesajı olarak gelir; düğmeler yalnız son mesajda görünür.
    /// </summary>
    public async Task<string> SendQuickRepliesAsync(
        string accessToken, string accountId, string recipientId, string text, IReadOnlyList<InstagramQuickReply> options, CancellationToken cancellationToken)
    {
        var quickReplies = options
            .Take(InstagramCodes.TemplateLimits.MaxQuickReplies)
            .Select(o => new { content_type = "text", title = Shorten(o.Title, InstagramCodes.TemplateLimits.MaxButtonTitleLength), payload = o.Payload })
            .ToList();
        if (quickReplies.Count == 0)
            return await SendTextAsync(accessToken, accountId, recipientId, text, cancellationToken);

        var body = new { recipient = new { id = recipientId }, message = new { text, quick_replies = quickReplies } };
        using var document = await SendAsync(HttpMethod.Post, $"{Uri.EscapeDataString(accountId)}/messages", accessToken, body, cancellationToken);
        return ReadString(document.RootElement, "message_id") ?? throw InstagramErrors.RequestFailed("Mesaj kimliği dönmedi.");
    }

    private static Dictionary<string, object> ToElement(InstagramCard card)
    {
        var element = new Dictionary<string, object> { ["title"] = Shorten(card.Title, InstagramCodes.TemplateLimits.MaxTitleLength) };
        if (!string.IsNullOrWhiteSpace(card.Subtitle))
            element["subtitle"] = Shorten(card.Subtitle, InstagramCodes.TemplateLimits.MaxTitleLength);
        if (IsHttpUrl(card.ImageUrl))
            element["image_url"] = card.ImageUrl!;
        if (IsHttpUrl(card.Url))
        {
            element["default_action"] = new { type = "web_url", url = card.Url };
            element["buttons"] = new[]
            {
                new { type = "web_url", url = card.Url, title = Shorten(card.ButtonTitle, InstagramCodes.TemplateLimits.MaxButtonTitleLength) },
            };
        }
        return element;
    }

    private static bool IsHttpUrl(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    private static string Shorten(string text, int max)
    {
        var value = text.Trim();
        return value.Length <= max ? value : value[..(max - 1)].TrimEnd() + "…";
    }

    /// <summary>Hesabın son değişen yazışmaları (en yeni önce); en çok <paramref name="limit"/> kadar.</summary>
    public async Task<IReadOnlyList<InstagramThreadSummary>> GetThreadsAsync(string accessToken, string accountId, int limit, CancellationToken cancellationToken)
    {
        var account = IsInstagramLoginToken(accessToken) ? "me" : Uri.EscapeDataString(accountId);
        using var document = await SendAsync(HttpMethod.Get, $"{account}/conversations?platform=instagram&fields=id,updated_time&limit={limit}", accessToken, null, cancellationToken);

        var threads = new List<InstagramThreadSummary>();
        foreach (var item in DataItems(document.RootElement))
        {
            if (ReadString(item, "id") is { } id && ReadDate(item, "updated_time") is { } updated)
                threads.Add(new InstagramThreadSummary(id, updated));
        }
        return threads;
    }

    /// <summary>Yazışmanın son mesajları (en yeni önce); en çok <paramref name="limit"/> kadar.</summary>
    public async Task<IReadOnlyList<InstagramThreadMessage>> GetThreadMessagesAsync(string accessToken, string threadId, int limit, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Get,
            $"{Uri.EscapeDataString(threadId)}?fields=messages.limit({limit}){{id,created_time,from,to,message,attachments,shares,story,is_unsupported}}",
            accessToken, null, cancellationToken);

        var messages = new List<InstagramThreadMessage>();
        if (!document.RootElement.TryGetProperty("messages", out var container))
            return messages;

        foreach (var item in DataItems(container))
        {
            if (ReadString(item, "id") is not { } id || ReadDate(item, "created_time") is not { } created)
                continue;

            var fromId = item.TryGetProperty("from", out var from) ? ReadString(from, "id") : null;
            var toId = item.TryGetProperty("to", out var to) ? DataItems(to).Select(r => ReadString(r, "id")).FirstOrDefault(r => r is not null) : null;
            var (attachmentType, attachmentUrl) = ReadAttachment(item);
            var isUnsupported = item.TryGetProperty("is_unsupported", out var unsupported) && unsupported.ValueKind == JsonValueKind.True;
            messages.Add(new InstagramThreadMessage(id, created, fromId, toId, ReadString(item, "message") ?? string.Empty, attachmentType, attachmentUrl, isUnsupported));
        }
        return messages;
    }

    /// <summary>
    /// Mesajın ilk eki. Okunan mesajda ek türü alan adından anlaşılır (bildirimdeki gibi "type" yazmaz); türler
    /// <see cref="InstagramCodes.AttachmentLabel"/>'daki adlarla yazılır.
    /// </summary>
    private static (string? Type, string? Url) ReadAttachment(JsonElement message)
    {
        if (DataItems(message.TryGetProperty("attachments", out var attachments) ? attachments : default).FirstOrDefault() is { ValueKind: JsonValueKind.Object } first)
        {
            if (first.TryGetProperty("image_data", out var image))
                return (ReadString(image, "animated_gif_url") is null ? "image" : "animated_image", ReadString(image, "url"));
            if (first.TryGetProperty("video_data", out var video))
                return ("video", ReadString(video, "url"));
            if (first.TryGetProperty("audio_data", out var audio))
                return ("audio", ReadString(audio, "url"));
            if (ReadString(first, "file_url") is { } fileUrl)
                return ("file", fileUrl);
            return ("attachment", null);
        }

        if (DataItems(message.TryGetProperty("shares", out var shares) ? shares : default).FirstOrDefault() is { ValueKind: JsonValueKind.Object } share)
            return ("share", ReadString(share, "link"));

        if (message.TryGetProperty("story", out var story) && story.TryGetProperty("mention", out var mention))
            return ("story_mention", ReadString(mention, "link"));

        return (null, null);
    }

    /// <summary>Graph listesinin "data" dizisindeki öğeler; dizi yoksa boş.</summary>
    private static IEnumerable<JsonElement> DataItems(JsonElement element)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray()
            : [];

    /// <summary>Graph tarihi ("2026-12-17T19:35:13+0000") UTC olarak; okunamazsa null.</summary>
    private static DateTime? ReadDate(JsonElement element, string name)
    {
        var text = ReadString(element, name);
        if (text is null)
            return null;

        // Graph saat farkını iki nokta olmadan yazar (+0000); .NET "+00:00" bekler.
        if (text.Length > 5 && (text[^5] == '+' || text[^5] == '-') && char.IsDigit(text[^1]))
            text = text[..^2] + ":" + text[^2..];

        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var value)
            ? value.UtcDateTime
            : null;
    }

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, string accessToken, object? body, CancellationToken cancellationToken)
    {
        var host = IsInstagramLoginToken(accessToken) ? InstagramLoginHost : UnifiedLoginHost;
        using var request = new HttpRequestMessage(method, $"{host}/{options.CurrentValue.GraphApiVersion}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(string.IsNullOrWhiteSpace(content) ? "{}" : content);
        }
        catch (JsonException)
        {
            throw InstagramErrors.RequestFailed($"Beklenmeyen yanıt (HTTP {(int)response.StatusCode}).");
        }

        if (response.IsSuccessStatusCode)
            return document;

        using (document)
        {
            var message = document.RootElement.TryGetProperty("error", out var error) ? ReadString(error, "message") : null;
            throw InstagramErrors.RequestFailed(message ?? $"HTTP {(int)response.StatusCode}");
        }
    }

    /// <summary>Instagram ile girişin anahtarı "IG" ile başlar; başka her anahtar birleşik girişin (graph.facebook.com) sayılır.</summary>
    internal static bool IsInstagramLoginToken(string accessToken)
        => accessToken.TrimStart().StartsWith("IG", StringComparison.Ordinal);

    /// <summary>Instagram kimlikleri bazen sayı, bazen metin döner; ikisi de metin olarak okunur.</summary>
    internal static string? ReadString(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
            return null;
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
