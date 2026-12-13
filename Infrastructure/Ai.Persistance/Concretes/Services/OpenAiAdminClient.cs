#nullable enable

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OpenAiAdminClient(
    IHttpClientFactory httpClientFactory,
    IOptions<OpenAiAdminOptions> options,
    ILogger<OpenAiAdminClient> logger) : IOpenAiAdminClient
{
    public const string HttpClientName = "openai-admin";

    /// <summary>Ay en çok 31 gün; günlük maliyet satırları tek sayfaya sığar.</summary>
    private const int MaxCostDays = 31;
    private const int MaxErrorLength = 300;

    private readonly OpenAiAdminOptions _options = options.Value;

    /// <inheritdoc />
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);

    /// <inheritdoc />
    public async Task<OpenAiProject> CreateProjectAsync(string name, CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Post, "organization/projects", new { name }, allowNotFound: false, cancellationToken);
        return new OpenAiProject(RequiredString(document!.RootElement, "id"), name);
    }

    /// <inheritdoc />
    public async Task<bool> IsProjectActiveAsync(string projectId, CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Get, ProjectPath(projectId), body: null, allowNotFound: true, cancellationToken);
        return document is not null && ReadString(document.RootElement, "status") != "archived";
    }

    /// <inheritdoc />
    public async Task<OpenAiServiceAccountKey> CreateServiceAccountKeyAsync(string projectId, string name, CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Post, $"{ProjectPath(projectId)}/service_accounts", new { name }, allowNotFound: false, cancellationToken);
        var serviceAccountId = RequiredString(document!.RootElement, "id");

        if (document.RootElement.TryGetProperty("api_key", out var key) && key.ValueKind == JsonValueKind.Object
            && ReadString(key, "value") is { Length: > 0 } apiKey)
            return new OpenAiServiceAccountKey(serviceAccountId, apiKey);

        logger.LogError("OpenAI servis hesabını açtı ama anahtar döndürmedi. ProjectId={ProjectId}", projectId);
        await DeleteServiceAccountAsync(projectId, serviceAccountId, cancellationToken);
        throw AppErrors.OpenAiAdminRequestFailed("OpenAI anahtar vermedi. Kuruluş ayarlarında servis hesabı anahtarlarına izin verildiğini denetleyin.");
    }

    /// <inheritdoc />
    public async Task DeleteServiceAccountAsync(string projectId, string serviceAccountId, CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Delete, $"{ProjectPath(projectId)}/service_accounts/{Uri.EscapeDataString(serviceAccountId)}",
            body: null, allowNotFound: true, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OpenAiSpendLimit?> GetSpendLimitAsync(string projectId, CancellationToken cancellationToken = default)
    {
        using var document = await SendAsync(HttpMethod.Get, $"{ProjectPath(projectId)}/spend_limit", body: null, allowNotFound: true, cancellationToken);
        if (document is null || !document.RootElement.TryGetProperty("threshold_amount", out var cents) || cents.ValueKind != JsonValueKind.Number)
            return null;

        var isEnforcing = document.RootElement.TryGetProperty("enforcement", out var enforcement)
            && enforcement.ValueKind == JsonValueKind.Object
            && ReadString(enforcement, "status") == "enforcing";
        return new OpenAiSpendLimit(cents.GetDecimal() / 100m, isEnforcing);
    }

    /// <inheritdoc />
    public async Task SetSpendLimitAsync(string projectId, decimal? monthlyLimitUsd, CancellationToken cancellationToken = default)
    {
        var path = $"{ProjectPath(projectId)}/spend_limit";
        using var document = monthlyLimitUsd is { } limit
            ? await SendAsync(HttpMethod.Post, path,
                new { threshold_amount = (long)Math.Round(limit * 100m, MidpointRounding.AwayFromZero), currency = "USD", interval = "month" },
                allowNotFound: false, cancellationToken)
            : await SendAsync(HttpMethod.Delete, path, body: null, allowNotFound: true, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<decimal> GetProjectCostAsync(string projectId, DateTime fromUtc, CancellationToken cancellationToken = default)
    {
        var startTime = new DateTimeOffset(DateTime.SpecifyKind(fromUtc.Date, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var query = $"organization/costs?start_time={startTime}&bucket_width=1d&limit={MaxCostDays}&group_by=project_id&project_ids={Uri.EscapeDataString(projectId)}";
        var total = 0m;
        string? page = null;

        do
        {
            using var document = await SendAsync(HttpMethod.Get, page is null ? query : $"{query}&page={Uri.EscapeDataString(page)}",
                body: null, allowNotFound: false, cancellationToken);
            var root = document!.RootElement;

            if (root.TryGetProperty("data", out var buckets) && buckets.ValueKind == JsonValueKind.Array)
                foreach (var bucket in buckets.EnumerateArray())
                    total += SumBucket(bucket, projectId);

            page = root.TryGetProperty("has_more", out var hasMore) && hasMore.ValueKind == JsonValueKind.True
                ? ReadString(root, "next_page")
                : null;
        }
        while (!string.IsNullOrEmpty(page));

        return total;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // YARDIMCILAR
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>Proje süzgeci istekte de var; başka projenin satırı yine de gelirse toplanmaz.</summary>
    private static decimal SumBucket(JsonElement bucket, string projectId)
    {
        if (!bucket.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return 0m;

        var total = 0m;
        foreach (var result in results.EnumerateArray())
        {
            if (ReadString(result, "project_id") == projectId
                && result.TryGetProperty("amount", out var amount) && amount.ValueKind == JsonValueKind.Object
                && amount.TryGetProperty("value", out var value))
                total += ReadDecimal(value);
        }

        return total;
    }

    /// <summary>Tutar sayı ya da metin, çok küçükse üslü (1.2e-05) gelebilir.</summary>
    private static decimal ReadDecimal(JsonElement value)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0m;
    }

    private static string ProjectPath(string projectId) => $"organization/projects/{Uri.EscapeDataString(projectId)}";

    private static string? ReadString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string RequiredString(JsonElement element, string property)
        => ReadString(element, property) is { Length: > 0 } text
            ? text
            : throw AppErrors.OpenAiAdminRequestFailed("OpenAI beklenmeyen bir yanıt verdi.");

    /// <summary>İsteği gönderir. allowNotFound ise 404'te null döner; diğer hatalarda OpenAI'ın mesajıyla AppException atar.</summary>
    private async Task<JsonDocument?> SendAsync(HttpMethod method, string path, object? body, bool allowNotFound, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            throw AppErrors.OpenAiAdminKeyMissing;

        using var client = httpClientFactory.CreateClient(HttpClientName);
        client.Timeout = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds));

        using var request = new HttpRequestMessage(method, $"{_options.BaseUrl.TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound)
                return null;

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.IsSuccessStatusCode)
                return JsonDocument.Parse(content);

            // Başarılı yanıtın gövdesi anahtar taşıyabilir, loglanmaz; hata gövdesinden yalnız mesaj alınır
            var message = ReadError(content);
            logger.LogWarning("OpenAI yönetim isteği başarısız. {Method} {Path} Status={Status} Error={Error}",
                method, path, (int)response.StatusCode, message);
            throw AppErrors.OpenAiAdminRequestFailed(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "OpenAI yönetici anahtarını kabul etmedi. Sunucudaki anahtarı denetleyin.",
                HttpStatusCode.Forbidden => $"OpenAI yönetici anahtarının bu işleme yetkisi yok. {message}".Trim(),
                _ => $"OpenAI isteği kabul etmedi: {message ?? ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)}"
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "OpenAI yönetim API'sinden yanıt alınamadı. {Method} {Path}", method, path);
            throw AppErrors.OpenAiAdminRequestFailed("OpenAI'dan yanıt alınamadı. Birkaç dakika sonra yeniden deneyin.");
        }
    }

    private static string? ReadError(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            var message = document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object
                    ? ReadString(error, "message")
                    : null;
            return message is { Length: > MaxErrorLength } ? message[..MaxErrorLength] : message;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
