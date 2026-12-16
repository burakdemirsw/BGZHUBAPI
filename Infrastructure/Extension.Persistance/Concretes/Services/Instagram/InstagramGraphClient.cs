using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Instagram;
using Extension.Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>Instagram hesabının kendi bilgisi: user_id bildirimlerdeki hesap kimliğidir.</summary>
public sealed record InstagramAccountProfile(string UserId, string? Username, string? Name);

/// <summary>
/// Instagram Graph API (Instagram ile giriş, graph.instagram.com): hesap bilgisi, mesaj bildirimi aboneliği, kişi bilgisi ve
/// mesaj gönderme. Erişim anahtarı adrese değil Authorization başlığına yazılır, istek kayıtlarına düşmez. Instagram'ın
/// hata mesajı <see cref="InstagramErrors.RequestFailed"/> ile müşteriye gösterilir.
/// </summary>
public sealed class InstagramGraphClient(IHttpClientFactory httpClientFactory, IOptionsMonitor<InstagramOptions> options)
{
    private const string BaseUrl = "https://graph.instagram.com";
    private const string HttpClientName = "extension-http-logger";

    public async Task<InstagramAccountProfile> GetAccountAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Get, "me?fields=user_id,username,name", accessToken, null, cancellationToken);
        var root = document.RootElement;
        var userId = ReadString(root, "user_id") ?? throw InstagramErrors.RequestFailed("Hesap kimliği okunamadı.");
        return new InstagramAccountProfile(userId, ReadString(root, "username"), ReadString(root, "name"));
    }

    /// <summary>Hesaba gelen mesajların bildirimini (webhook) bu uygulamaya açar; tekrar çağrılması zararsızdır.</summary>
    public async Task SubscribeToMessagesAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(HttpMethod.Post, "me/subscribed_apps?subscribed_fields=messages", accessToken, null, cancellationToken);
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

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, string accessToken, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"{BaseUrl}/{options.CurrentValue.GraphApiVersion}/{path}");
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
