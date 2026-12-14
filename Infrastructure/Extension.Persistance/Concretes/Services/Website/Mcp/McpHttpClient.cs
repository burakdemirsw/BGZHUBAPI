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

    /// <param name="providerName">Hata metinlerinde geçen ad.</param>
    /// <param name="authorization"><c>Authorization</c> başlığının değeri, sunucunun istediği biçimde.</param>
    /// <returns>Aracın metin çıktısı.</returns>
    public async Task<string> CallToolAsync(
        string providerName, Uri endpoint, string authorization, string toolName, IReadOnlyDictionary<string, string> arguments, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { jsonrpc = "2.0", id = RequestId, method = "tools/call", @params = new { name = toolName, arguments } }),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        request.Headers.TryAddWithoutValidation("Accept", $"application/json, {EventStreamMediaType}");
        request.Headers.TryAddWithoutValidation("MCP-Protocol-Version", ProtocolVersion);

        using var client = httpClientFactory.CreateClient("extension-http-logger");
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw AppErrors.McpTokenRejected(providerName);
        if (!response.IsSuccessStatusCode)
            throw AppErrors.McpCallFailed(providerName, $"{(int)response.StatusCode} {Shorten(body)}");

        var isEventStream = response.Content.Headers.ContentType?.MediaType == EventStreamMediaType;
        return ReadToolOutput(providerName, isEventStream ? ReadEvents(body) : [body]);
    }

    private static string ReadToolOutput(string providerName, IEnumerable<string> messages)
    {
        foreach (var message in messages)
        {
            using var document = ParseOrNull(message);
            // Akışta yanıttan önce bildirim de gelebilir; onlarda result / error yoktur.
            if (document is null || document.RootElement.ValueKind != JsonValueKind.Object)
                continue;

            if (document.RootElement.TryGetProperty("error", out var error))
                throw AppErrors.McpCallFailed(providerName, Shorten(error.TryGetProperty("message", out var text) ? text.ToString() : error.GetRawText()));

            if (!document.RootElement.TryGetProperty("result", out var result))
                continue;

            var output = ReadText(result);
            return result.TryGetProperty("isError", out var isError) && isError.ValueKind == JsonValueKind.True
                ? throw AppErrors.McpCallFailed(providerName, Shorten(output))
                : output;
        }

        throw AppErrors.McpCallFailed(providerName, "yanıt okunamadı");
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
