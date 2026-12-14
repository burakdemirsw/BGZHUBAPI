#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.Services;
using Anthropic;
using Anthropic.Core;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Organization.Analytics.Cost;
using Anthropic.Models.Models;
using Anthropic.Models.Organization.Workspaces;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class AnthropicAdminClient(
    IHttpClientFactory httpClientFactory,
    IOptions<AnthropicAdminOptions> options,
    ILogger<AnthropicAdminClient> logger) : IAnthropicAdminClient
{
    public const string HttpClientName = "anthropic-admin";

    /// <summary>İsteğin hangi çalışma alanına yazılacağını söyleyen başlık; yönetim isteklerinde gönderilmez.</summary>
    internal const string WorkspaceHeader = "anthropic-workspace-id";

    // Anahtarın alana erişimi bu modelin bilgisi okunarak denenir; ücretsizdir
    private const string AccessProbeModel = "claude-haiku-5-5";
    private const decimal CentsPerDollar = 100m;
    private const int MinTimeoutSeconds = 5;
    private const int MaxErrorLength = 300;

    private readonly AnthropicAdminOptions _options = options.Value;

    /// <inheritdoc />
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);

    /// <inheritdoc />
    public async Task<ClaudeWorkspace> CreateWorkspaceAsync(string name, CancellationToken cancellationToken = default)
    {
        var workspace = await SendAsync("çalışma alanı açma",
            client => client.Organization.Workspaces.Create(new WorkspaceCreateParams { Name = name }, cancellationToken),
            workspaceId: null, cancellationToken);
        return new ClaudeWorkspace(workspace.ID, workspace.Name);
    }

    /// <inheritdoc />
    public async Task<bool> IsWorkspaceActiveAsync(string workspaceId, CancellationToken cancellationToken = default)
        => await SendAsync("çalışma alanı okuma", async client =>
        {
            try
            {
                var workspace = await client.Organization.Workspaces.Retrieve(workspaceId, new WorkspaceRetrieveParams(), cancellationToken);
                return workspace.ArchivedAt is null;
            }
            catch (AnthropicApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }
        }, workspaceId: null, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> CanSendToWorkspaceAsync(string workspaceId, CancellationToken cancellationToken = default)
        => await SendAsync("çalışma alanı erişimi", async client =>
        {
            try
            {
                await client.Models.Retrieve(AccessProbeModel, new ModelRetrieveParams(), cancellationToken);
                return true;
            }
            catch (AnthropicApiException ex) when (IsWorkspaceRejected((int)ex.StatusCode))
            {
                return false;
            }
        }, workspaceId, cancellationToken);

    /// <inheritdoc />
    public async Task<decimal> GetWorkspaceCostAsync(string workspaceId, DateTime fromUtc, CancellationToken cancellationToken = default)
    {
        // Claude iki ucu da saat başına yuvarlar; içinde bulunulan saatte açılan alanın henüz aralığı yoktur
        var now = DateTime.UtcNow;
        var from = DateTime.SpecifyKind(fromUtc.Date.AddHours(fromUtc.Hour), DateTimeKind.Utc);
        if (from >= now.Date.AddHours(now.Hour))
            return 0m;

        // Gruplama olmadığından bütün aralık tek satırda döner
        var page = await SendAsync("harcama okuma",
            client => client.Beta.Organization.Analytics.Cost.List(
                new CostListParams { StartingAt = new DateTimeOffset(from), WorkspaceIds = [workspaceId] }, cancellationToken),
            workspaceId: null, cancellationToken);
        return page.Items.Sum(item => ReadAmount(item.Cost.Amount)) / CentsPerDollar;
    }

    /// <summary>Anahtar geçersiz (401), alana yetkisi yok (403) ya da alan anahtarın erişiminde değil / arşivli (404).</summary>
    internal static bool IsWorkspaceRejected(int? statusCode) => statusCode is 401 or 403 or 404;

    private static decimal ReadAmount(string? cents)
        => decimal.TryParse(cents, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0m;

    /// <summary>İsteği gönderir; hatada Claude'un mesajıyla AppException atar. workspaceId doluysa istek o alan adına gider.</summary>
    private async Task<T> SendAsync<T>(string operation, Func<IAnthropicClient, Task<T>> send, string? workspaceId, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            throw AppErrors.AnthropicAdminKeyMissing;

        using var httpClient = httpClientFactory.CreateClient(HttpClientName);
        httpClient.Timeout = Timeout.InfiniteTimeSpan; // Süreyi SDK yönetir
        // Adres ve kimlik açıkça verilir: sunucudaki ANTHROPIC_* ortam değişkenleri isteği başka yere yönlendirmesin
        var client = new AnthropicClient(new ClientOptions
        {
            ApiKey = _options.ApiKey.Trim(),
            AuthToken = null,
            BaseUrl = _options.BaseUrl.TrimEnd('/'),
            HttpClient = httpClient,
            MaxRetries = 0,
            Timeout = TimeSpan.FromSeconds(Math.Max(MinTimeoutSeconds, _options.TimeoutSeconds)),
            ExtraHeaders = CreateWorkspaceHeaders(workspaceId)
        });

        try
        {
            return await send(client);
        }
        catch (AnthropicApiException ex)
        {
            var message = ReadError(ex.ResponseBody);
            logger.LogWarning("Claude yönetim isteği başarısız. İşlem={Operation} Status={Status} Error={Error}", operation, (int)ex.StatusCode, message);
            throw AppErrors.AnthropicAdminRequestFailed(ex.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Claude kuruluş anahtarını kabul etmedi. Sunucudaki anahtarı denetleyin.",
                HttpStatusCode.Forbidden => $"Claude kuruluş anahtarının bu işleme yetkisi yok. {message}".Trim(),
                _ => $"Claude isteği kabul etmedi: {message ?? ((int)ex.StatusCode).ToString(CultureInfo.InvariantCulture)}"
            });
        }
        catch (Exception ex) when (ex is AnthropicException or HttpRequestException or TimeoutException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Claude yönetim API'sinden yanıt alınamadı. İşlem={Operation}", operation);
            throw AppErrors.AnthropicAdminRequestFailed("Claude'dan yanıt alınamadı. Birkaç dakika sonra yeniden deneyin.");
        }
    }

    /// <summary>İsteği verilen çalışma alanına yazdıran başlıklar; alan boşsa başlık eklenmez.</summary>
    internal static Dictionary<string, string> CreateWorkspaceHeaders(string? workspaceId)
        => string.IsNullOrEmpty(workspaceId) ? [] : new Dictionary<string, string> { [WorkspaceHeader] = workspaceId };

    private static string? ReadError(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        try
        {
            using var document = JsonDocument.Parse(content);
            var message = document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var text) && text.ValueKind == JsonValueKind.String
                    ? text.GetString()
                    : null;
            return message is { Length: > MaxErrorLength } ? message[..MaxErrorLength] : message;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
