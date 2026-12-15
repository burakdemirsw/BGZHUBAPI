using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.KnowledgeBase;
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
/// Aynı şirketten gelen binlerce mesaj için sağlayıcı/model/ayar/bilgi tabanı/extension sorguları
/// yalnızca önbellek süresi dolduğunda tekrar çalışır.
/// </summary>
public sealed class AiChatContextService : IAiChatContextService
{
    private const string CacheKeyPrefix = "aichat:ctx:";

    private readonly ICompanyExtensionRepository _companyExtensionRepository;
    private readonly IAiProviderRepository _aiProviderRepository;
    private readonly IAiModelRepository _aiModelRepository;
    private readonly IAiProviderSettingDefinitionRepository _aiProviderSettingDefinitionRepository;
    private readonly IAiToolGapReasonRepository _aiToolGapReasonRepository;
    private readonly IKnowledgeBaseService _knowledgeBaseService;
    private readonly IKnowledgeBaseCacheSignal _knowledgeBaseCacheSignal;
    private readonly INebimIntegratorService _nebimIntegratorService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AiChatContextService> _logger;
    private readonly TimeSpan _configCacheDuration;
    private readonly TimeSpan _nebimConnectionCacheDuration;

    public AiChatContextService(
        ICompanyExtensionRepository companyExtensionRepository,
        IAiProviderRepository aiProviderRepository,
        IAiModelRepository aiModelRepository,
        IAiProviderSettingDefinitionRepository aiProviderSettingDefinitionRepository,
        IAiToolGapReasonRepository aiToolGapReasonRepository,
        IKnowledgeBaseService knowledgeBaseService,
        IKnowledgeBaseCacheSignal knowledgeBaseCacheSignal,
        INebimIntegratorService nebimIntegratorService,
        IMemoryCache cache,
        IOptions<AiChatProcessingOptions> options,
        ILogger<AiChatContextService> logger)
    {
        _companyExtensionRepository = companyExtensionRepository;
        _aiProviderRepository = aiProviderRepository;
        _aiModelRepository = aiModelRepository;
        _aiProviderSettingDefinitionRepository = aiProviderSettingDefinitionRepository;
        _aiToolGapReasonRepository = aiToolGapReasonRepository;
        _knowledgeBaseService = knowledgeBaseService;
        _knowledgeBaseCacheSignal = knowledgeBaseCacheSignal;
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
                .Select(x => new AiChatExtensionInfo(
                    x.ExtensionId, x.Extension.Code, x.Extension.Mention, x.Priority, x.Extension.Name,
                    x.Extension.Category == null ? null : x.Extension.Category.Name))
                .ToListAsync(cancellationToken));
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
                            : null,
                        AiSettingKeys.ParseDecimal(settings.GetValueOrDefault(AiSettingKeys.CachedInputPrice)),
                        AiSettingKeys.ParseDecimal(settings.GetValueOrDefault(AiSettingKeys.CacheWritePrice)),
                        AiSettingKeys.ParseInt(settings.GetValueOrDefault(AiSettingKeys.LongPromptThreshold)),
                        AiSettingKeys.ParseDecimal(settings.GetValueOrDefault(AiSettingKeys.LongPromptMultiplier)));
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
    public Task<AiChatKnowledgeInfo> GetKnowledgeAsync(Guid companyId, Guid? extensionId, CancellationToken cancellationToken = default)
    {
        // Anahtar bilgi bankasının sürümünü taşır: kayıt değişince bu sunucu eski önbelleği kullanmaz.
        return GetOrCreateAsync($"knowledge:{_knowledgeBaseCacheSignal.Version}:{companyId}:{extensionId}", async () =>
        {
            var entries = await _knowledgeBaseService.GetPromptEntriesAsync(companyId, KnowledgeBaseApps.AiChat, extensionId, cancellationToken);
            return new AiChatKnowledgeInfo(
                entries.Where(e => e.Usage == KnowledgeBaseUsages.Policy).ToList(),
                entries.Where(e => e.Usage == KnowledgeBaseUsages.Instruction).ToList(),
                entries.Where(e => e.Usage == KnowledgeBaseUsages.Knowledge).ToList());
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
