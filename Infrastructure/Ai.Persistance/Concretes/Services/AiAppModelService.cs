using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.AiAppModel;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// AI uygulamalarının modeli (dbo.AiAppModelSettings, uygulama + şirket başına tek satır; şirket boşsa genel
    /// varsayılan). Uygulamalar listesi Bilgi Bankası'nınkiyle aynıdır (<see cref="KnowledgeBaseApps"/>). Seçenekler ve
    /// kayıtlar <c>ConfigCacheSeconds</c> süresince önbelleklenir; kaydetme bu sunucudaki önbelleği temizler, diğer
    /// sunucular süre dolunca görür.
    /// </summary>
    public sealed class AiAppModelService : IAiAppModelService
    {
        private const string OptionsCacheKey = "aiappmodel:options";
        private const string RowsCacheKeyPrefix = "aiappmodel:rows:";

        private readonly IAiAppModelSettingRepository _settingRepository;
        private readonly IAiModelRepository _aiModelRepository;
        private readonly IUserRepository _userRepository;
        private readonly IRoleUserService _roleUserService;
        private readonly IMemoryCache _cache;
        private readonly TimeSpan _cacheDuration;

        public AiAppModelService(
            IAiAppModelSettingRepository settingRepository,
            IAiModelRepository aiModelRepository,
            IUserRepository userRepository,
            IRoleUserService roleUserService,
            IMemoryCache cache,
            IOptions<AiChatProcessingOptions> options)
        {
            _settingRepository = settingRepository;
            _aiModelRepository = aiModelRepository;
            _userRepository = userRepository;
            _roleUserService = roleUserService;
            _cache = cache;
            _cacheDuration = TimeSpan.FromSeconds(Math.Max(1, options.Value.ConfigCacheSeconds));
        }

        /// <inheritdoc />
        public async Task<AiAppModelSettingsResponse> GetAsync(Guid userId, AiAppModelRequest request, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(request?.AppCode);
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var isSystemAdmin = await IsSystemAdminAsync(userId, cancellationToken);
            return await BuildResponseAsync(app, companyId, isSystemAdmin, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<AiAppModelSettingsResponse> SaveAsync(Guid userId, SaveAiAppModelRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var app = ValidateApp(request.AppCode);
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            if (!await IsSystemAdminAsync(userId, cancellationToken))
                throw AppErrors.SystemAdminRequired;

            var providerId = NullIfEmpty(request.AiProviderId);
            var modelId = providerId is null ? null : NullIfEmpty(request.AiModelId);
            if (providerId is { } selectedProviderId)
                await EnsureSelectableAsync(selectedProviderId, modelId, cancellationToken);

            Guid? ownerCompanyId = request.IsGeneral ? null : companyId;
            var entity = await _settingRepository
                .GetWhere(s => s.AppCode == app && s.CompanyId == ownerCompanyId)
                .FirstOrDefaultAsync(cancellationToken);
            var now = DateTime.UtcNow;

            if (providerId is not { } aiProviderId)
            {
                if (entity is not null)
                    _settingRepository.Remove(entity);
            }
            else if (entity is null)
            {
                await _settingRepository.AddAsync(new AiAppModelSetting
                {
                    Id = Guid.NewGuid(),
                    AppCode = app,
                    CompanyId = ownerCompanyId,
                    AiProviderId = aiProviderId,
                    AiModelId = modelId,
                    CreatedDate = now,
                    UpdatedDate = now,
                });
            }
            else
            {
                entity.AiProviderId = aiProviderId;
                entity.AiModelId = modelId;
                entity.UpdatedDate = now;
            }

            await _settingRepository.SaveChangesAsync();
            _cache.Remove(RowsCacheKeyPrefix + app);

            return await BuildResponseAsync(app, companyId, isSystemAdmin: true, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<AiAppModelSelection?> ResolveAsync(string appCode, Guid companyId, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(appCode);
            var providers = await GetCachedOptionsAsync(cancellationToken);
            var rows = await GetCachedRowsAsync(app, cancellationToken);
            return Resolve(providers, rows, companyId);
        }

        /// <inheritdoc />
        public async Task<List<AiModelProviderOption>> GetProviderOptionsAsync(CancellationToken cancellationToken = default)
        {
            var models = await _aiModelRepository
                .GetWhere(m => !m.IsBlocked && !m.AiProvider.IsBlocked && !string.IsNullOrWhiteSpace(m.ModelCode), tracking: false)
                .Select(m => new
                {
                    m.Id,
                    m.Name,
                    m.ModelCode,
                    m.PriorityOrder,
                    m.AiProviderId,
                    ProviderName = m.AiProvider.FirmDescription,
                    ProviderCreatedDate = m.AiProvider.CreatedDate,
                })
                .ToListAsync(cancellationToken);

            return models
                .GroupBy(m => new { m.AiProviderId, m.ProviderName, m.ProviderCreatedDate })
                .OrderBy(g => g.Key.ProviderCreatedDate)
                .Select(g => new AiModelProviderOption(
                    g.Key.AiProviderId,
                    g.Key.ProviderName?.Trim() ?? string.Empty,
                    g.OrderBy(m => m.PriorityOrder)
                        .ThenBy(m => m.Name)
                        .Select(m => new AiModelOption(m.Id, m.Name?.Trim() ?? string.Empty, m.ModelCode.Trim()))
                        .ToList()))
                .ToList();
        }

        /// <inheritdoc />
        public async Task EnsureSelectableAsync(Guid aiProviderId, Guid? aiModelId, CancellationToken cancellationToken = default)
        {
            var providers = await GetProviderOptionsAsync(cancellationToken);
            var provider = providers.FirstOrDefault(p => p.Id == aiProviderId);
            if (provider is null || (aiModelId is { } modelId && !provider.Models.Any(m => m.Id == modelId)))
                throw AppErrors.AiAppModelInvalid;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        private sealed record SettingRow(Guid? CompanyId, Guid AiProviderId, Guid? AiModelId);

        /// <summary>Şirketin seçimi → genel varsayılan → modeli olan ilk aktif sağlayıcı; kullanılamayan seçim atlanır.</summary>
        private static AiAppModelSelection? Resolve(IReadOnlyList<AiModelProviderOption> providers, IReadOnlyList<SettingRow> rows, Guid companyId)
        {
            if (rows.FirstOrDefault(r => r.CompanyId == companyId) is { } companyRow
                && Select(providers, companyRow, AiAppModelSources.Company) is { } companySelection)
                return companySelection;

            if (rows.FirstOrDefault(r => r.CompanyId is null) is { } generalRow
                && Select(providers, generalRow, AiAppModelSources.General) is { } generalSelection)
                return generalSelection;

            var first = providers.FirstOrDefault(p => p.Models.Count > 0);
            return first is null ? null : Build(first, null, AiAppModelSources.Default);
        }

        private static AiAppModelSelection? Select(IReadOnlyList<AiModelProviderOption> providers, SettingRow row, string source)
        {
            var provider = providers.FirstOrDefault(p => p.Id == row.AiProviderId && p.Models.Count > 0);
            return provider is null ? null : Build(provider, row.AiModelId, source);
        }

        /// <summary>Seçilen model (aktifse) başa alınır; sağlayıcının diğer modelleri öncelik sırasıyla yedektir.</summary>
        private static AiAppModelSelection Build(AiModelProviderOption provider, Guid? preferredModelId, string source)
        {
            // OrderBy kararlıdır: diğer modeller öncelik sırasını korur.
            var models = provider.Models.OrderBy(m => m.Id == preferredModelId ? 0 : 1).ToList();
            var codes = models.Select(m => m.ModelCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return new AiAppModelSelection(provider.Id, provider.Name, DisplayName(models[0]), codes, source);
        }

        private async Task<AiAppModelSettingsResponse> BuildResponseAsync(string app, Guid companyId, bool isSystemAdmin, CancellationToken cancellationToken)
        {
            var providers = await GetCachedOptionsAsync(cancellationToken);
            var rows = await GetCachedRowsAsync(app, cancellationToken);
            var selection = Resolve(providers, rows, companyId);

            return new AiAppModelSettingsResponse(
                app,
                isSystemAdmin,
                ToChoice(providers, rows.FirstOrDefault(r => r.CompanyId is null)),
                ToChoice(providers, rows.FirstOrDefault(r => r.CompanyId == companyId)),
                selection is null
                    ? null
                    : new AiAppModelEffectiveResponse(selection.Source, selection.AiProviderId, selection.ProviderName, selection.ModelName),
                isSystemAdmin ? providers.ToList() : []);
        }

        private static AiAppModelChoiceResponse? ToChoice(IReadOnlyList<AiModelProviderOption> providers, SettingRow? row)
        {
            if (row is null)
                return null;

            var provider = providers.FirstOrDefault(p => p.Id == row.AiProviderId);
            var model = row.AiModelId is { } modelId ? provider?.Models.FirstOrDefault(m => m.Id == modelId) : null;
            var isAvailable = provider is { Models.Count: > 0 } && (row.AiModelId is null || model is not null);
            return new AiAppModelChoiceResponse(
                row.AiProviderId,
                provider?.Name ?? "Pasif sağlayıcı",
                row.AiModelId,
                row.AiModelId is null ? null : model is null ? "Pasif model" : DisplayName(model),
                isAvailable);
        }

        private static string DisplayName(AiModelOption model) =>
            string.IsNullOrWhiteSpace(model.Name) ? model.ModelCode : model.Name;

        private async Task<IReadOnlyList<AiModelProviderOption>> GetCachedOptionsAsync(CancellationToken cancellationToken) =>
            await _cache.GetOrCreateAsync(OptionsCacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = _cacheDuration;
                return (IReadOnlyList<AiModelProviderOption>)await GetProviderOptionsAsync(cancellationToken);
            }) ?? [];

        private async Task<IReadOnlyList<SettingRow>> GetCachedRowsAsync(string app, CancellationToken cancellationToken) =>
            await _cache.GetOrCreateAsync(RowsCacheKeyPrefix + app, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = _cacheDuration;
                return (IReadOnlyList<SettingRow>)await _settingRepository
                    .GetWhere(s => s.AppCode == app, tracking: false)
                    .Select(s => new SettingRow(s.CompanyId, s.AiProviderId, s.AiModelId))
                    .ToListAsync(cancellationToken);
            }) ?? [];

        private static string ValidateApp(string? appCode)
        {
            var code = appCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code) || !KnowledgeBaseApps.All.Contains(code))
                throw AppErrors.AiAppModelInvalidRequest("Geçerli bir uygulama seçin.");
            return code;
        }

        private static Guid? NullIfEmpty(Guid? id) => id is { } value && value != Guid.Empty ? value : null;

        private Task<bool> IsSystemAdminAsync(Guid userId, CancellationToken cancellationToken) =>
            _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

        private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await _userRepository
                .GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            return companyId is { } id && id != Guid.Empty ? id : throw AppErrors.CompanyAccessDenied;
        }
    }
}
