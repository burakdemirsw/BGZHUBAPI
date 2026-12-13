#nullable enable

using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class CompanyAiKeyRouter(
    ICompanyAiKeyRepository repository,
    CompanyAiKeyCipher cipher,
    IMemoryCache cache,
    IOptions<AiChatProcessingOptions> options,
    ILogger<CompanyAiKeyRouter> logger) : ICompanyAiKeyRouter
{
    private const string OpenAiHost = "api.openai.com";
    private const string CacheKeyPrefix = "companyaikey:";

    /// <summary>Geçersiz anahtar bu süre denenmez: her istek önce reddedilip sonra yeniden gönderilmesin.</summary>
    private static readonly TimeSpan RejectedDuration = TimeSpan.FromMinutes(5);

    /// <summary>Anahtarı olmayan şirket de önbelleklenir (ApiKey boş).</summary>
    private sealed record CachedKey(string? ApiKey);

    /// <inheritdoc />
    public async Task<LlmHttpResult> SendAsync(
        Guid? companyId,
        string url,
        string sharedApiKey,
        Func<string, Task<LlmHttpResult>> send,
        CancellationToken cancellationToken = default)
    {
        if (companyId is not { } id || id == Guid.Empty || !IsOpenAiAddress(url)
            || await GetCompanyKeyAsync(id, cancellationToken) is not { } companyKey)
            return await send(sharedApiKey);

        var result = await send(companyKey);
        if (result.StatusCode != HttpStatusCode.Unauthorized)
            return result;

        await MarkRejectedAsync(id, cancellationToken);
        return await send(sharedApiKey);
    }

    /// <inheritdoc />
    public void Invalidate(Guid companyId) => cache.Remove(CacheKeyPrefix + companyId);

    private static bool IsOpenAiAddress(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.Equals(uri.Host, OpenAiHost, StringComparison.OrdinalIgnoreCase);

    /// <summary>Anahtar okunamazsa (tablo yok, çözülemedi) AI durmaz, ortak anahtar kullanılır.</summary>
    private async Task<string?> GetCompanyKeyAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeyPrefix + companyId;
        if (cache.TryGetValue(cacheKey, out CachedKey? cached) && cached is not null)
            return cached.ApiKey;

        string? apiKey = null;
        try
        {
            var encrypted = await repository
                .GetWhere(k => k.CompanyId == companyId && k.IsEnabled && k.EncryptedApiKey != null, tracking: false)
                .Select(k => k.EncryptedApiKey)
                .FirstOrDefaultAsync(cancellationToken);

            apiKey = cipher.TryDecrypt(companyId, encrypted);
            if (encrypted is not null && apiKey is null)
                logger.LogError("Şirketin OpenAI anahtarı çözülemedi, ortak anahtar kullanılıyor; anahtar yenilenmeli. CompanyId={CompanyId}", companyId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Şirketin OpenAI anahtarı okunamadı, ortak anahtar kullanılıyor. CompanyId={CompanyId}", companyId);
        }

        cache.Set(cacheKey, new CachedKey(apiKey), TimeSpan.FromSeconds(Math.Max(1, options.Value.ConfigCacheSeconds)));
        return apiKey;
    }

    private async Task MarkRejectedAsync(Guid companyId, CancellationToken cancellationToken)
    {
        logger.LogWarning("OpenAI şirketin anahtarını kabul etmedi, istek ortak anahtarla gönderiliyor. CompanyId={CompanyId}", companyId);
        cache.Set(CacheKeyPrefix + companyId, new CachedKey(null), RejectedDuration);

        try
        {
            var now = DateTime.UtcNow;
            await repository
                .GetWhere(k => k.CompanyId == companyId, tracking: false)
                .ExecuteUpdateAsync(s => s.SetProperty(k => k.LastRejectedDate, now), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Anahtarın reddedildiği kaydedilemedi. CompanyId={CompanyId}", companyId);
        }
    }
}
