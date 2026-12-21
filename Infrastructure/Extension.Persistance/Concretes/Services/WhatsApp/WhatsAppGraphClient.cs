using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Services.WhatsApp;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.WhatsApp;

/// <summary>Numaranın WhatsApp'taki bilgisi: ekranda görünen numara ve onaylı işletme adı.</summary>
public sealed record WhatsAppPhoneNumberProfile(string? DisplayPhoneNumber, string? VerifiedName);

/// <summary>WhatsApp'ın medya kaydı: süreli indirme adresi (anahtar ister), türü ve boyu.</summary>
public sealed record WhatsAppMediaInfo(string Url, string? MimeType, long? FileSize);

/// <summary>
/// WhatsApp Cloud API (graph.facebook.com): numara bilgisi, hesabın bildirim aboneliği, mesaj gönderme ve medya okuma. Meta
/// uygulaması Instagram'ınkiyle aynıdır; Graph sürümü appsettings → Instagram:GraphApiVersion'dır. Erişim anahtarı adrese değil
/// Authorization başlığına yazılır, istek kayıtlarına düşmez. WhatsApp'ın hata mesajı <see cref="WhatsAppErrors.RequestFailed"/>
/// ile müşteriye gösterilir.
/// </summary>
public sealed class WhatsAppGraphClient(IHttpClientFactory httpClientFactory, IOptionsMonitor<InstagramOptions> options)
{
    private const string Host = "https://graph.facebook.com";
    private const string HttpClientName = "extension-http-logger";
    private const string MessagingProduct = "whatsapp";
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Numaranın bilgisi; anahtar numaraya erişemiyorsa hata fırlatır.</summary>
    public async Task<WhatsAppPhoneNumberProfile> GetPhoneNumberAsync(string accessToken, string phoneNumberId, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Get, $"{Uri.EscapeDataString(phoneNumberId)}?fields=display_phone_number,verified_name",
            accessToken, null, cancellationToken);
        return new WhatsAppPhoneNumberProfile(ReadString(document.RootElement, "display_phone_number"), ReadString(document.RootElement, "verified_name"));
    }

    /// <summary>Anahtarı veren Meta uygulamasının kimliği (App ID); bildirimler bu uygulamanın webhook adresine gider.</summary>
    public async Task<string?> GetAppIdAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Get, "app?fields=id", accessToken, null, cancellationToken);
        return ReadString(document.RootElement, "id");
    }

    /// <summary>Numara bu WhatsApp Business hesabında mı.</summary>
    public async Task<bool> HasPhoneNumberAsync(string accessToken, string businessAccountId, string phoneNumberId, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Get, $"{Uri.EscapeDataString(businessAccountId)}/phone_numbers?fields=id&limit=100",
            accessToken, null, cancellationToken);
        return DataItems(document.RootElement).Any(item => ReadString(item, "id") == phoneNumberId);
    }

    /// <summary>Hesabın mesaj bildirimlerini uygulamaya açar (bildirimler uygulamanın webhook adresine gelir).</summary>
    public async Task SubscribeAppAsync(string accessToken, string businessAccountId, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Post, $"{Uri.EscapeDataString(businessAccountId)}/subscribed_apps", accessToken, null, cancellationToken);
        if (document.RootElement.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False)
            throw WhatsAppErrors.RequestFailed("Mesaj bildirimleri açılamadı.");
    }

    public Task<string> SendTextAsync(string accessToken, string phoneNumberId, string to, string text, CancellationToken cancellationToken)
        => SendMessageAsync(accessToken, phoneNumberId, to, "text",
            new { preview_url = true, body = Shorten(text, WhatsAppCodes.MaxMessageLength) }, cancellationToken);

    public Task<string> SendImageAsync(string accessToken, string phoneNumberId, string to, string imageUrl, string? caption, CancellationToken cancellationToken)
    {
        if (!IsHttpUrl(imageUrl))
            throw WhatsAppErrors.RequestFailed("Görselin adresi geçersiz.");

        var image = new Dictionary<string, object> { ["link"] = imageUrl };
        if (!string.IsNullOrWhiteSpace(caption))
            image["caption"] = Shorten(caption.Trim(), WhatsAppCodes.InteractiveLimits.MaxBodyLength);
        return SendMessageAsync(accessToken, phoneNumberId, to, "image", image, cancellationToken);
    }

    /// <summary>
    /// Ürün kartı: bağlantısı varsa görselli başlık + metin + bağlantı düğmesi (cta_url), yoksa açıklamalı görsel, görseli de yoksa
    /// metin.
    /// </summary>
    public Task<string> SendCardAsync(string accessToken, string phoneNumberId, string to, WhatsAppCard card, CancellationToken cancellationToken)
    {
        var body = Shorten(string.IsNullOrWhiteSpace(card.Subtitle) ? card.Title : $"{card.Title}\n{card.Subtitle}", WhatsAppCodes.InteractiveLimits.MaxBodyLength);
        if (!IsHttpUrl(card.Url))
            return IsHttpUrl(card.ImageUrl)
                ? SendImageAsync(accessToken, phoneNumberId, to, card.ImageUrl!, body, cancellationToken)
                : SendTextAsync(accessToken, phoneNumberId, to, body, cancellationToken);

        var interactive = new Dictionary<string, object>
        {
            ["type"] = "cta_url",
            ["body"] = new { text = body },
            ["action"] = new
            {
                name = "cta_url",
                parameters = new { display_text = Shorten(card.ButtonTitle, WhatsAppCodes.InteractiveLimits.MaxButtonTitleLength), url = card.Url },
            },
        };
        if (IsHttpUrl(card.ImageUrl))
            interactive["header"] = new { type = "image", image = new { link = card.ImageUrl } };
        return SendMessageAsync(accessToken, phoneNumberId, to, "interactive", interactive, cancellationToken);
    }

    /// <summary>
    /// Seçenekli mesaj: en çok üç seçenek düğme, fazlası liste olur (en çok on). Aynı yazılı iki seçenek WhatsApp'ta reddedilir; ikincisi
    /// atlanır. Seçenek yoksa düz metin gider.
    /// </summary>
    public Task<string> SendChoicesAsync(
        string accessToken, string phoneNumberId, string to, string text, IReadOnlyList<WhatsAppQuickReply> options, string listButtonTitle,
        CancellationToken cancellationToken)
    {
        var useList = options.Count > WhatsAppCodes.InteractiveLimits.MaxButtons;
        var titleLimit = useList ? WhatsAppCodes.InteractiveLimits.MaxRowTitleLength : WhatsAppCodes.InteractiveLimits.MaxButtonTitleLength;
        var choices = options
            .Select((option, index) => (
                Id: Shorten(string.IsNullOrWhiteSpace(option.Payload) ? $"option_{index + 1}" : option.Payload.Trim(), WhatsAppCodes.InteractiveLimits.MaxPayloadLength),
                Title: Shorten(option.Title.Trim(), titleLimit)))
            .Where(choice => choice.Title.Length > 0)
            .DistinctBy(choice => choice.Title)
            .DistinctBy(choice => choice.Id)
            .Take(useList ? WhatsAppCodes.InteractiveLimits.MaxListRows : WhatsAppCodes.InteractiveLimits.MaxButtons)
            .ToList();
        if (choices.Count == 0)
            return SendTextAsync(accessToken, phoneNumberId, to, text, cancellationToken);

        var body = new { text = Shorten(string.IsNullOrWhiteSpace(text) ? "Seçin" : text, WhatsAppCodes.InteractiveLimits.MaxBodyLength) };
        object interactive = useList
            ? new
            {
                type = "list",
                body,
                action = new
                {
                    button = Shorten(listButtonTitle, WhatsAppCodes.InteractiveLimits.MaxButtonTitleLength),
                    sections = new[] { new { rows = choices.Select(c => new { id = c.Id, title = c.Title }).ToArray() } },
                },
            }
            : new
            {
                type = "button",
                body,
                action = new { buttons = choices.Select(c => new { type = "reply", reply = new { id = c.Id, title = c.Title } }).ToArray() },
            };
        return SendMessageAsync(accessToken, phoneNumberId, to, "interactive", interactive, cancellationToken);
    }

    /// <summary>Medyanın süreli indirme adresi; WhatsApp medyayı yaklaşık 30 gün tutar.</summary>
    public async Task<WhatsAppMediaInfo> GetMediaAsync(string accessToken, string mediaId, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Get, Uri.EscapeDataString(mediaId), accessToken, null, cancellationToken);
        var root = document.RootElement;
        var url = ReadString(root, "url") ?? throw WhatsAppErrors.RequestFailed("Medyanın adresi dönmedi.");
        long? size = root.TryGetProperty("file_size", out var fileSize) && fileSize.TryGetInt64(out var bytes) ? bytes : null;
        return new WhatsAppMediaInfo(url, ReadString(root, "mime_type"), size);
    }

    /// <summary>
    /// Medyayı indirir (adres erişim anahtarı ister). Boyu sınırı aşarsa ya da indirilemezse null döner. Yalnız Meta'nın içerik
    /// sunucularından indirilir.
    /// </summary>
    public async Task<MemoryStream?> DownloadMediaAsync(string accessToken, string url, long maxBytes, CancellationToken cancellationToken)
    {
        if (!IsMetaContentUrl(url, out var uri))
            return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await httpClientFactory.CreateClient().SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > maxBytes)
            return null;

        var buffer = new MemoryStream();
        await using (var source = await response.Content.ReadAsStreamAsync(timeout.Token))
        {
            var chunk = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(chunk, timeout.Token)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                {
                    await buffer.DisposeAsync();
                    return null;
                }
                buffer.Write(chunk, 0, read);
            }
        }

        if (buffer.Length == 0)
        {
            await buffer.DisposeAsync();
            return null;
        }
        buffer.Position = 0;
        return buffer;
    }

    private async Task<string> SendMessageAsync(
        string accessToken, string phoneNumberId, string to, string type, object content, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object>
        {
            ["messaging_product"] = MessagingProduct,
            ["recipient_type"] = "individual",
            ["to"] = to,
            ["type"] = type,
            [type] = content,
        };
        using var document = await SendAsync(HttpMethod.Post, $"{Uri.EscapeDataString(phoneNumberId)}/messages", accessToken, body, cancellationToken);
        return DataItems(document.RootElement, "messages").Select(m => ReadString(m, "id")).FirstOrDefault(id => id is not null)
            ?? throw WhatsAppErrors.RequestFailed("Mesaj kimliği dönmedi.");
    }

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, string accessToken, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"{Host}/{options.CurrentValue.GraphApiVersion}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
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
            throw WhatsAppErrors.RequestFailed($"Beklenmeyen yanıt (HTTP {(int)response.StatusCode}).");
        }

        if (response.IsSuccessStatusCode)
            return document;

        using (document)
            throw WhatsAppErrors.RequestFailed(ReadError(document.RootElement) ?? $"HTTP {(int)response.StatusCode}");
    }

    /// <summary>WhatsApp'ın hata mesajı; ayrıntısı (error_data.details) varsa eklenir.</summary>
    internal static string? ReadError(JsonElement root)
    {
        if (!root.TryGetProperty("error", out var error))
            return null;
        var message = ReadString(error, "message");
        var details = error.TryGetProperty("error_data", out var data) ? ReadString(data, "details") : null;
        return details is null || details == message ? message : message is null ? details : $"{message} ({details})";
    }

    private static IEnumerable<JsonElement> DataItems(JsonElement element, string name = "data")
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var data) && data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray()
            : [];

    private static bool IsHttpUrl(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>Yalnız Meta'nın içerik sunucuları (lookaside.fbsbx.com, *.fbcdn.net, *.whatsapp.net) ve https.</summary>
    private static bool IsMetaContentUrl(string? url, out Uri uri)
    {
        uri = null!;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) || parsed.Scheme != Uri.UriSchemeHttps)
            return false;

        var host = "." + parsed.Host.ToLowerInvariant();
        if (!host.EndsWith(".fbsbx.com", StringComparison.Ordinal) && !host.EndsWith(".fbcdn.net", StringComparison.Ordinal)
            && !host.EndsWith(".whatsapp.net", StringComparison.Ordinal))
            return false;
        uri = parsed;
        return true;
    }

    /// <summary>Metni sınıra göre kısaltır; emoji gibi iki karakterlik harfleri bölmez.</summary>
    internal static string Shorten(string text, int maxLength)
    {
        if (text.Length <= maxLength)
            return text;
        var end = maxLength - 1;
        if (end > 0 && char.IsHighSurrogate(text[end - 1]))
            end--;
        return text[..end] + "…";
    }

    /// <summary>WhatsApp kimlikleri bazen sayı, bazen metin döner; ikisi de metin olarak okunur.</summary>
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
