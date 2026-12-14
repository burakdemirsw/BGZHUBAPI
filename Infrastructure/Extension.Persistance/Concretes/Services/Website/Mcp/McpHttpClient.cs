using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;

namespace Extension.Persistance.Concretes.Services.Website.Mcp;

/// <summary>Çağrılacak MCP sunucusu.</summary>
/// <param name="ProviderName">Hata metinlerinde geçen ad.</param>
/// <param name="Authorization"><c>Authorization</c> başlığının değeri, sunucunun istediği biçimde.</param>
/// <param name="HttpClientName">Sağlayıcının kurallarını (istek sınırı, log) taşıyan HTTP istemcisi.</param>
/// <param name="PrepareRequest">O istemcinin istekte beklediği bilgileri yazar.</param>
public sealed record McpServer(
    string ProviderName, Uri Endpoint, string Authorization, string HttpClientName, Action<HttpRequestMessage>? PrepareRequest = null);

/// <summary>Aracın metin çıktısı; IsError ise hatanın metni.</summary>
public sealed record McpToolOutput(string Text, bool IsError);

/// <summary>
/// MCP sunucusunun aracını "streamable HTTP" ile çağırır (JSON-RPC <c>tools/call</c>). Oturum açmayan sunucular içindir:
/// her çağrı tek başınadır. Yanıt düz JSON ya da olay akışı (SSE) olabilir.
/// </summary>
public sealed class McpHttpClient(IHttpClientFactory httpClientFactory)
{
    private const string ProtocolVersion = "2025-06-18";
    private const string EventStreamMediaType = "text/event-stream";
    private const string DataPrefix = "data:";
    private const int RequestId = 1;
    private const int MaxErrorLength = 500;

    /// <summary>Aracın bildirdiği hata çıktıda döner; sunucuya ulaşılamaması ve okunamayan yanıt hata fırlatır.</summary>
    public async Task<McpToolOutput> CallToolAsync(
        McpServer server, string toolName, IReadOnlyDictionary<string, string> arguments, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, server.Endpoint)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { jsonrpc = "2.0", id = RequestId, method = "tools/call", @params = new { name = toolName, arguments } }),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.TryAddWithoutValidation("Authorization", server.Authorization);
        request.Headers.TryAddWithoutValidation("Accept", $"application/json, {EventStreamMediaType}");
        request.Headers.TryAddWithoutValidation("MCP-Protocol-Version", ProtocolVersion);
        server.PrepareRequest?.Invoke(request);

        using var client = httpClientFactory.CreateClient(server.HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw AppErrors.McpTokenRejected(server.ProviderName);
        if (!response.IsSuccessStatusCode)
            throw AppErrors.McpCallFailed(server.ProviderName, $"{(int)response.StatusCode} {Shorten(body)}");

        var isEventStream = response.Content.Headers.ContentType?.MediaType == EventStreamMediaType;
        return ReadToolOutput(isEventStream ? ReadEvents(body) : [body])
            ?? throw AppErrors.McpCallFailed(server.ProviderName, "yanıt okunamadı");
    }

    private static McpToolOutput? ReadToolOutput(IEnumerable<string> messages)
    {
        foreach (var message in messages)
        {
            using var document = ParseOrNull(message);
            // Akışta yanıttan önce bildirim de gelebilir; onlarda result / error yoktur.
            if (document is null || document.RootElement.ValueKind != JsonValueKind.Object)
                continue;

            if (document.RootElement.TryGetProperty("error", out var error))
                return new McpToolOutput(Shorten(error.TryGetProperty("message", out var text) ? text.ToString() : error.GetRawText()), IsError: true);

            if (!document.RootElement.TryGetProperty("result", out var result))
                continue;

            var output = ReadText(result);
            return result.TryGetProperty("isError", out var isError) && isError.ValueKind == JsonValueKind.True
                ? new McpToolOutput(Shorten(output), IsError: true)
                : new McpToolOutput(output, IsError: false);
        }

        return null;
    }

    private static string ReadText(JsonElement result)
        => result.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array
            ? string.Join('\n', content.EnumerateArray()
                .Select(item => item.TryGetProperty("text", out var text) ? text.GetString() : null)
                .Where(text => text is not null))
            : string.Empty;

    /// <summary>Olay akışındaki olayların verisi; bir olayın verisi birden çok <c>data:</c> satırına bölünebilir.</summary>
    private static IEnumerable<string> ReadEvents(string body)
        => body.ReplaceLineEndings("\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(item => string.Join('\n', item.Split('\n')
                .Where(line => line.StartsWith(DataPrefix, StringComparison.Ordinal))
                .Select(line => line[DataPrefix.Length..].TrimStart())))
            .Where(data => data.Length > 0);

    private static JsonDocument? ParseOrNull(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Shorten(string text) => text.Length <= MaxErrorLength ? text : text[..MaxErrorLength] + "…";
}
