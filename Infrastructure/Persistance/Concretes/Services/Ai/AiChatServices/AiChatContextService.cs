using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.Repositories;
using Application.Services;
using Application.Services.Nebim;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Sohbet turunda ihtiyaç duyulan konfigürasyon verilerini IMemoryCache üzerinden sunar.
/// Aynı şirketten gelen binlerce mesaj için asistan/model/bilgi tabanı/extension sorguları
/// yalnızca önbellek süresi dolduğunda tekrar çalışır.
/// </summary>
public sealed class AiChatContextService : IAiChatContextService
{
    private const string CacheKeyPrefix = "aichat:ctx:";

    private readonly ICompanyExtensionRepository _companyExtensionRepository;
    private readonly IAiAssistantRepository _aiAssistantRepository;
    private readonly IAiModelRepository _aiModelRepository;
    private readonly IAiKnowledgeRepository _aiKnowledgeRepository;
    private readonly INebimIntegratorService _nebimIntegratorService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AiChatContextService> _logger;
    private readonly TimeSpan _configCacheDuration;
    private readonly TimeSpan _nebimConnectionCacheDuration;

    public AiChatContextService(
        ICompanyExtensionRepository companyExtensionRepository,
        IAiAssistantRepository aiAssistantRepository,
        IAiModelRepository aiModelRepository,
        IAiKnowledgeRepository aiKnowledgeRepository,
        INebimIntegratorService nebimIntegratorService,
        IMemoryCache cache,
        IOptions<AiChatProcessingOptions> options,
        ILogger<AiChatContextService> logger)
    {
        _companyExtensionRepository = companyExtensionRepository;
        _aiAssistantRepository = aiAssistantRepository;
        _aiModelRepository = aiModelRepository;
        _aiKnowledgeRepository = aiKnowledgeRepository;
        _nebimIntegratorService = nebimIntegratorService;
        _cache = cache;
        _logger = logger;
        _configCacheDuration = TimeSpan.FromSeconds(Math.Max(1, options.Value.ConfigCacheSeconds));
        _nebimConnectionCacheDuration = TimeSpan.FromSeconds(Math.Max(1, options.Value.NebimConnectionCacheSeconds));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AiChatExtensionInfo>> GetActiveExtensionsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync<IReadOnlyList<AiChatExtensionInfo>>($"ext:{companyId}", async () =>
            await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == companyId && x.IsEnabled && x.Extension.IsActive, tracking: false)
                .OrderByDescending(x => x.Priority)
                .ThenByDescending(x => x.UpdatedDate)
                .Select(x => new AiChatExtensionInfo(x.ExtensionId, x.Extension.Code, x.Extension.Mention, x.Priority))
                .ToListAsync(cancellationToken));
    }

    /// <inheritdoc />
    public async Task<AiChatAssistantInfo?> GetAssistantAsync(Guid companyId, Guid? assistantId, CancellationToken cancellationToken = default)
    {
        if (assistantId.HasValue)
        {
            var explicitAssistant = await GetOrCreateAsync($"assistant:{assistantId.Value}", async () =>
                await _aiAssistantRepository
                    .GetWhere(a => a.Id == assistantId.Value, tracking: false)
                    .Select(a => new AiChatAssistantInfo(a.Id, a.CompanyId, a.AiProviderId))
                    .FirstOrDefaultAsync(cancellationToken));

            if (explicitAssistant is not null)
                return explicitAssistant;
        }

        return await GetOrCreateAsync($"assistant:company:{companyId}", async () =>
            await _aiAssistantRepository
                .GetWhere(a => a.CompanyId == companyId && !a.IsBlocked, tracking: false)
                .OrderBy(a => a.CreatedDate)
                .Select(a => new AiChatAssistantInfo(a.Id, a.CompanyId, a.AiProviderId))
                .FirstOrDefaultAsync(cancellationToken));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetOrderedModelCodesAsync(Guid aiProviderId, CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync<IReadOnlyList<string>>($"models:{aiProviderId}", async () =>
            await _aiModelRepository
                .GetWhere(m => m.AiProviderId == aiProviderId && !m.IsBlocked, tracking: false)
                .OrderBy(m => m.PriorityOrder)
                .ThenBy(m => m.Name)
                .Select(m => m.ModelCode)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToListAsync(cancellationToken));
    }

    /// <inheritdoc />
    public Task<AiChatKnowledgeInfo> GetKnowledgeAsync(Guid companyId, Guid assistantId, Guid extensionId, CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync($"knowledge:{companyId}:{assistantId}:{extensionId}", async () =>
        {
            // Prompt metinleri ve dinamik yönergeler aynı tablodadır; tek sorguda çekilip bellekte ayrılır.
            var items = await _aiKnowledgeRepository
                .GetWhere(k => k.CompanyId == companyId && k.AiAssistantId == assistantId && k.ExtensionId == extensionId, tracking: false)
                .OrderBy(k => k.CreatedDate)
                .Select(k => new { k.Prop, k.Value, k.UpdatedDate })
                .ToListAsync(cancellationToken);

            var knowledgeTexts = items
                .Where(k => !AiChatInstructionBuilder.IsGuidanceProp(k.Prop))
                .Select(k => k.Value)
                .ToList();

            var guidanceMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in items.Where(k => AiChatInstructionBuilder.IsGuidanceProp(k.Prop)).OrderByDescending(k => k.UpdatedDate))
            {
                if (string.IsNullOrWhiteSpace(item.Prop) || string.IsNullOrWhiteSpace(item.Value))
                    continue;

                guidanceMap.TryAdd(item.Prop, item.Value.Trim());
            }

            return new AiChatKnowledgeInfo(knowledgeTexts, guidanceMap);
        });
    }

    /// <inheritdoc />
    public async Task<bool> CanAccessNebimAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"{CacheKeyPrefix}nebim:{companyId}";
        if (_cache.TryGetValue(cacheKey, out bool isReachable) && isReachable)
            return true;

        try
        {
            await _nebimIntegratorService.ConnectAsync(companyId, cancellationToken);
            // Yalnızca başarılı sonuç önbelleklenir; hata durumunda bir sonraki mesaj tekrar dener.
            _cache.Set(cacheKey, true, _nebimConnectionCacheDuration);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Nebim Integrator erişim kontrolü başarısız. CompanyId={CompanyId}", companyId);
            return false;
        }
    }

    private async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory)
    {
        var cacheKey = CacheKeyPrefix + key;
        if (_cache.TryGetValue(cacheKey, out T? cached) && cached is not null)
            return cached;

        var value = await factory();
        if (value is not null)
            _cache.Set(cacheKey, value, _configCacheDuration);

        return value;
    }
}
