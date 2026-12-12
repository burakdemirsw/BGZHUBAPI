using Ai.Application.DTOs.Ai;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.Repositories;
using Extension.Application.Repositories;
using Ai.Application.Services;
using Extension.Application.Services.Nebim;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Sohbet turunda ihtiyaç duyulan konfigürasyon verilerini IMemoryCache üzerinden sunar.
/// Aynı şirketten gelen binlerce mesaj için asistan/sağlayıcı/model/ayar/bilgi tabanı/extension sorguları
/// yalnızca önbellek süresi dolduğunda tekrar çalışır.
/// </summary>
public sealed class AiChatContextService : IAiChatContextService
{
    private const string CacheKeyPrefix = "aichat:ctx:";

    private readonly ICompanyExtensionRepository _companyExtensionRepository;
    private readonly IAiAssistantRepository _aiAssistantRepository;
    private readonly IAiProviderRepository _aiProviderRepository;
    private readonly IAiModelRepository _aiModelRepository;
    private readonly IAiProviderSettingDefinitionRepository _aiProviderSettingDefinitionRepository;
    private readonly IAiToolGapReasonRepository _aiToolGapReasonRepository;
    private readonly IAiKnowledgeRepository _aiKnowledgeRepository;
    private readonly INebimIntegratorService _nebimIntegratorService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AiChatContextService> _logger;
    private readonly TimeSpan _configCacheDuration;
    private readonly TimeSpan _nebimConnectionCacheDuration;

    public AiChatContextService(
        ICompanyExtensionRepository companyExtensionRepository,
        IAiAssistantRepository aiAssistantRepository,
        IAiProviderRepository aiProviderRepository,
        IAiModelRepository aiModelRepository,
        IAiProviderSettingDefinitionRepository aiProviderSettingDefinitionRepository,
        IAiToolGapReasonRepository aiToolGapReasonRepository,
        IAiKnowledgeRepository aiKnowledgeRepository,
        INebimIntegratorService nebimIntegratorService,
        IMemoryCache cache,
        IOptions<AiChatProcessingOptions> options,
        ILogger<AiChatContextService> logger)
    {
        _companyExtensionRepository = companyExtensionRepository;
        _aiAssistantRepository = aiAssistantRepository;
        _aiProviderRepository = aiProviderRepository;
        _aiModelRepository = aiModelRepository;
        _aiProviderSettingDefinitionRepository = aiProviderSettingDefinitionRepository;
        _aiToolGapReasonRepository = aiToolGapReasonRepository;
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
                // Sohbette kullanılmayan eklenti etiketle yazılsa da seçilmez, etiketsiz mesajda da varsayılan olmaz
                .GetWhere(x => x.CompanyId == companyId && x.IsEnabled && x.IsChatEnabled && x.Extension.IsActive, tracking: false)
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
                    .Select(a => new AiChatAssistantInfo(a.Id, a.CompanyId, a.AiProviderId, a.AiModelId))
                    .FirstOrDefaultAsync(cancellationToken));

            if (explicitAssistant is not null)
                return explicitAssistant;
        }

        return await GetOrCreateAsync($"assistant:company:{companyId}", async () =>
            await _aiAssistantRepository
                .GetWhere(a => a.CompanyId == companyId && !a.IsBlocked, tracking: false)
                .OrderBy(a => a.CreatedDate)
                .Select(a => new AiChatAssistantInfo(a.Id, a.CompanyId, a.AiProviderId, a.AiModelId))
                .FirstOrDefaultAsync(cancellationToken));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // AI PROVIDER / MODEL / SETTINGS
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public Task<IReadOnlyList<AiChatProviderInfo>> GetActiveProvidersAsync(CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync<IReadOnlyList<AiChatProviderInfo>>("providers", async () =>
            await _aiProviderRepository
                .GetWhere(p => !p.IsBlocked, tracking: false)
                .OrderBy(p => p.CreatedDate)
                .Select(p => new AiChatProviderInfo(p.Id, p.FirmDescription))
                .ToListAsync(cancellationToken));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AiChatModelInfo>> GetModelsAsync(Guid aiProviderId, CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync<IReadOnlyList<AiChatModelInfo>>($"provider-models:{aiProviderId}", async () =>
        {
            var models = await _aiModelRepository
                .GetWhere(m => m.AiProviderId == aiProviderId && !m.IsBlocked && !string.IsNullOrWhiteSpace(m.ModelCode), tracking: false)
                .OrderBy(m => m.PriorityOrder)
                .ThenBy(m => m.Name)
                .Select(m => new
                {
                    m.Id,
                    m.ModelCode,
                    Settings = m.AiModelSettingDefinitions
                        .Where(d => d.IsActive)
                        .Select(d => new { d.Key, Value = d.AiModelSettings.Select(s => s.Value).FirstOrDefault(), d.DefaultValue })
                        .ToList()
                })
                .ToListAsync(cancellationToken);

            return models
                .Select(m =>
                {
                    var settings = ToSettingDictionary(m.Settings.Select(s => (s.Key, s.Value, s.DefaultValue)));
                    return new AiChatModelInfo(
                        m.Id,
                        m.ModelCode,
                        AiSettingKeys.ParseInt(settings.GetValueOrDefault(AiSettingKeys.OutputTokenLimit)),
                        AiSettingKeys.ParseDecimal(settings.GetValueOrDefault(AiSettingKeys.InputPrice)),
                        AiSettingKeys.ParseDecimal(settings.GetValueOrDefault(AiSettingKeys.OutputPrice)),
                        AiSettingKeys.ParseDecimal(settings.GetValueOrDefault(AiSettingKeys.Temperature)),
                        AiSettingKeys.ParseDecimal(settings.GetValueOrDefault(AiSettingKeys.TopP)),
                        settings.GetValueOrDefault(AiSettingKeys.ReasoningEffort) is { } effort && !string.IsNullOrWhiteSpace(effort)
                            ? effort.Trim().ToLowerInvariant()
                            : null);
                })
                .ToList();
        });
    }

    /// <inheritdoc />
    public async Task<AiChatModelInfo?> FindModelAsync(Guid aiProviderId, string? modelCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modelCode))
            return null;

        var models = await GetModelsAsync(aiProviderId, cancellationToken);
        return models.FirstOrDefault(m => string.Equals(m.ModelCode.Trim(), modelCode.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetOrderedModelCodesAsync(Guid aiProviderId, Guid? preferredModelId = null, CancellationToken cancellationToken = default)
    {
        var models = await GetModelsAsync(aiProviderId, cancellationToken);

        // OrderBy kararlıdır: tercih edilen model başa alınır, diğerleri PriorityOrder sırasını korur.
        return models
            .OrderBy(m => m.Id == preferredModelId ? 0 : 1)
            .Select(m => m.ModelCode.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc />
    public Task<AiChatProviderSettings> GetProviderSettingsAsync(Guid aiProviderId, CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync($"provider-settings:{aiProviderId}", async () =>
        {
            var items = await _aiProviderSettingDefinitionRepository
                .GetWhere(d => d.AiProviderId == aiProviderId && d.IsActive, tracking: false)
                .Select(d => new { d.Key, Value = d.AiProviderSettings.Select(s => s.Value).FirstOrDefault(), d.DefaultValue })
                .ToListAsync(cancellationToken);

            return AiSettingKeys.ToProviderSettings(ToSettingDictionary(items.Select(i => (i.Key, i.Value, i.DefaultValue))));
        });
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AiChatToolGapReasonInfo>> GetToolGapReasonsAsync(CancellationToken cancellationToken = default)
    {
        return GetOrCreateAsync<IReadOnlyList<AiChatToolGapReasonInfo>>("tool-gap-reasons", async () =>
            await _aiToolGapReasonRepository
                .GetAll(tracking: false)
                .Select(r => new AiChatToolGapReasonInfo(r.Id, r.Code, r.IsActive))
                .ToListAsync(cancellationToken));
    }

    // Boş bırakılan değer "girilmemiş" sayılır ve tanımın DefaultValue'su kullanılır.
    private static Dictionary<string, string> ToSettingDictionary(IEnumerable<(string Key, string? Value, string? DefaultValue)> items)
    {
        var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value, defaultValue) in items)
        {
            var effectiveValue = string.IsNullOrWhiteSpace(value) ? defaultValue : value;
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(effectiveValue))
                settings.TryAdd(key.Trim(), effectiveValue.Trim());
        }

        return settings;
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
