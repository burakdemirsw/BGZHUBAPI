using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.AiAppAnswer;
using Ai.Application.DTOs.AiAppModel;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.AiChatServices;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Persistance.Concretes.Services.Billing;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// AI uygulamalarının cevap kuralları (dbo.AiAppAnswerSettings, uygulama + şirket başına tek satır; şirket boşsa genel).
    /// Kayıtlar <c>ConfigCacheSeconds</c> süresince önbelleklenir; kaydetme bu sunucudaki önbelleği temizler, diğer sunucular
    /// süre dolunca görür.
    /// </summary>
    public sealed class AiAppAnswerSettingService : IAiAppAnswerSettingService
    {
        private const string RowsCacheKeyPrefix = "aiappanswer:rows:";

        private readonly IAiAppAnswerSettingRepository _settingRepository;
        private readonly IAiAppModelService _appModelService;
        private readonly IAiChatContextService _contextService;
        private readonly IAiCreditSettingsService _creditSettingsService;
        private readonly IUserRepository _userRepository;
        private readonly IRoleUserService _roleUserService;
        private readonly IMemoryCache _cache;
        private readonly TimeSpan _cacheDuration;

        public AiAppAnswerSettingService(
            IAiAppAnswerSettingRepository settingRepository,
            IAiAppModelService appModelService,
            IAiChatContextService contextService,
            IAiCreditSettingsService creditSettingsService,
            IUserRepository userRepository,
            IRoleUserService roleUserService,
            IMemoryCache cache,
            IOptions<AiChatProcessingOptions> options)
        {
            _settingRepository = settingRepository;
            _appModelService = appModelService;
            _contextService = contextService;
            _creditSettingsService = creditSettingsService;
            _userRepository = userRepository;
            _roleUserService = roleUserService;
            _cache = cache;
            _cacheDuration = TimeSpan.FromSeconds(Math.Max(1, options.Value.ConfigCacheSeconds));
        }

        /// <inheritdoc />
        public async Task<AiAppAnswerSettingsResponse> GetAsync(Guid userId, AiAppAnswerSettingsRequest request, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(request?.AppCode);
            return await BuildResponseAsync(app, await GetEditorAsync(userId, cancellationToken), cancellationToken);
        }

        /// <inheritdoc />
        public async Task<AiAppAnswerSettingsResponse> SaveAsync(Guid userId, SaveAiAppAnswerSettingsRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var app = ValidateApp(request.AppCode);
            var editor = await GetEditorAsync(userId, cancellationToken);
            if (request.IsGeneral && !editor.IsSystemAdmin)
                throw AppErrors.SystemAdminRequired;
            if (!request.IsGeneral && !editor.CanEditCompany)
                throw AppErrors.AiAnswerSettingDenied;
            if (request.Values is { } values)
                Validate(values);

            Guid? ownerCompanyId = request.IsGeneral ? null : editor.CompanyId;
            var entity = await _settingRepository
                .GetWhere(s => s.AppCode == app && s.CompanyId == ownerCompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            if (request.Values is null)
            {
                if (entity is not null)
                    _settingRepository.Remove(entity);
            }
            else
            {
                var now = DateTime.UtcNow;
                if (entity is null)
                {
                    entity = new AiAppAnswerSetting { Id = Guid.NewGuid(), AppCode = app, CompanyId = ownerCompanyId, CreatedDate = now };
                    await _settingRepository.AddAsync(entity);
                }

                entity.IsWebSearchEnabled = request.Values.IsWebSearchEnabled;
                entity.MaxWebSearches = request.Values.MaxWebSearches;
                entity.MaxWebPages = request.Values.MaxWebPages;
                entity.MaxCreditsPerQuestion = request.Values.MaxCreditsPerQuestion;
                entity.DefaultEffort = AiAnswerEfforts.Find(request.Values.DefaultEffort)?.Code;
                entity.MaxEffort = AiAnswerEfforts.Find(request.Values.MaxEffort)?.Code;
                entity.IsThinkingEnabled = request.Values.IsThinkingEnabled;
                entity.UpdatedDate = now;
            }

            await _settingRepository.SaveChangesAsync();
            _cache.Remove(RowsCacheKeyPrefix + app);

            return await BuildResponseAsync(app, editor, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<AiAnswerEffortOptions> GetEffortOptionsAsync(Guid userId, AiAppAnswerSettingsRequest request, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(request?.AppCode);
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var rows = await GetCachedRowsAsync(app, cancellationToken);
            return BuildEffortOptions(
                Merge(GeneralOf(rows), CompanyOf(rows, companyId)),
                await ReadModelAsync(await _appModelService.ResolveAsync(app, companyId, cancellationToken), cancellationToken));
        }

        /// <inheritdoc />
        public async Task<AiAnswerRules> ResolveAsync(
            string appCode, Guid companyId, AiAppModelSelection model, string? requestedEffort = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(model);
            var rows = await GetCachedRowsAsync(ValidateApp(appCode), cancellationToken);
            var effective = Merge(GeneralOf(rows), CompanyOf(rows, companyId));
            var abilities = await ReadModelAsync(model, cancellationToken);
            var isThinkingOff = IsThinkingOff(effective, abilities);
            var effort = ResolveEffort(effective, abilities, requestedEffort);
            decimal? maxCostUsd = effective.MaxCreditsPerQuestion is { } credits
                ? AiCreditCalculator.ToUsd(credits, await _creditSettingsService.GetAsync(cancellationToken))
                : null;

            // Kimse düzey seçmediyse ve modelin kendi seviyesi bu düzeylerden biri değilse ("none") modelin ayarı bozulmaz
            var isKnownLevel = new[] { requestedEffort, effective.DefaultEffort, abilities.OwnEffort }.Any(code => AiAnswerEfforts.Find(code) is not null);

            return new AiAnswerRules(
                effort,
                abilities.OwnEffort is null || !isKnownLevel ? null : effort.Code,
                effective.IsWebSearchEnabled && abilities.CanSearchWeb,
                LimitOf(effective.MaxWebSearches, effort),
                LimitOf(effective.MaxWebPages, effort),
                maxCostUsd,
                IsThinkingEnabled: !isThinkingOff);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        private sealed record SettingRow(Guid? CompanyId, AiAnswerSettingValues Values);

        private sealed record Editor(Guid CompanyId, bool IsSystemAdmin, bool CanEditCompany);

        /// <param name="OwnEffort">Modelin ayarlarındaki düşünme seviyesi; boşsa model düşünme seviyesi almaz.</param>
        /// <param name="CanTurnOffThinking">Model düşünmeden cevaplayabilir; değilse düşünme ayarı uygulanmaz.</param>
        private sealed record ModelAbilities(bool CanSearchWeb, string? OwnEffort, bool CanTurnOffThinking);

        private async Task<ModelAbilities> ReadModelAsync(AiAppModelSelection? model, CancellationToken cancellationToken)
        {
            if (model is null)
                return new ModelAbilities(false, null, false);

            var modelCode = model.ModelCodes.FirstOrDefault();
            var info = await _contextService.FindModelAsync(model.AiProviderId, modelCode, cancellationToken);
            return new ModelAbilities(AiProviderKind.CanSearchWeb(model.ProviderName), info?.ReasoningEffort, CanTurnOffThinking(model.ProviderName, modelCode, info));
        }

        /// <summary>Claude'da modele göre (Opus 5.5 / Fable kapatamaz); OpenAI'da yalnız düşünen (seviye alan) model kapatılır.</summary>
        private static bool CanTurnOffThinking(string? providerName, string? modelCode, AiChatModelInfo? info)
            => AiProviderKind.Resolve(providerName) switch
            {
                AiProviderKind.Anthropic => AnthropicThinking.CanTurnOff(modelCode),
                AiProviderKind.OpenAi => info?.ReasoningEffort is not null,
                _ => false
            };

        private static bool IsThinkingOff(AiAnswerSettingValues effective, ModelAbilities model)
            => effective.IsThinkingEnabled == false && model.CanTurnOffThinking;

        /// <summary>Düşünme kapalıyken izin verilen en yüksek düzey: derin araştırma düşünmeden yapılmaz.</summary>
        private static string? MaxEffortOf(AiAnswerSettingValues effective, ModelAbilities model)
            => IsThinkingOff(effective, model) ? AiAnswerEfforts.LowerOf(effective.MaxEffort, AiAnswerEfforts.MaxWithoutThinking) : effective.MaxEffort;

        private static AiAnswerEffort ResolveEffort(AiAnswerSettingValues effective, ModelAbilities model, string? requestedEffort = null)
            => AiAnswerEfforts.Resolve(MaxEffortOf(effective, model), requestedEffort, effective.DefaultEffort, model.OwnEffort);

        private static AiAnswerEffortOptions BuildEffortOptions(AiAnswerSettingValues effective, ModelAbilities model)
        {
            var canSearch = effective.IsWebSearchEnabled && model.CanSearchWeb;
            var highest = AiAnswerEfforts.Find(MaxEffortOf(effective, model)) ?? AiAnswerEfforts.All[^1];
            return new AiAnswerEffortOptions(
                model.OwnEffort is not null || canSearch,
                canSearch,
                ResolveEffort(effective, model).Code,
                AiAnswerEfforts.All
                    .Select(effort => new AiAnswerEffortLevel(
                        effort.Code,
                        effort.LimitPercent <= highest.LimitPercent,
                        effort.IsDeepResearch,
                        canSearch ? LimitOf(effective.MaxWebSearches, effort) : 0,
                        canSearch ? LimitOf(effective.MaxWebPages, effort) : 0))
                    .ToList());
        }

        /// <summary>Sınırın düzeye düşen payı; sıfırdan büyük sınırda en az 1.</summary>
        private static int LimitOf(int? limit, AiAnswerEffort effort)
            => limit is > 0 and { } value ? Math.Max(1, value * effort.LimitPercent / 100) : 0;

        private static AiAnswerSettingValues GeneralOf(IReadOnlyList<SettingRow> rows)
        {
            var initial = AiAnswerSettingBounds.InitialGeneral;
            return rows.FirstOrDefault(r => r.CompanyId is null)?.Values is { } saved
                ? saved with { MaxWebSearches = saved.MaxWebSearches ?? initial.MaxWebSearches, MaxWebPages = saved.MaxWebPages ?? initial.MaxWebPages }
                : initial;
        }

        private static AiAnswerSettingValues? CompanyOf(IReadOnlyList<SettingRow> rows, Guid companyId)
            => rows.FirstOrDefault(r => r.CompanyId == companyId)?.Values;

        private static AiAnswerSettingValues Merge(AiAnswerSettingValues general, AiAnswerSettingValues? company)
            => company is null
                ? general
                : new AiAnswerSettingValues(
                    general.IsWebSearchEnabled && company.IsWebSearchEnabled,
                    company.MaxWebSearches ?? general.MaxWebSearches,
                    company.MaxWebPages ?? general.MaxWebPages,
                    company.MaxCreditsPerQuestion ?? general.MaxCreditsPerQuestion,
                    company.DefaultEffort ?? general.DefaultEffort,
                    company.MaxEffort ?? general.MaxEffort,
                    company.IsThinkingEnabled ?? general.IsThinkingEnabled);

        private async Task<AiAppAnswerSettingsResponse> BuildResponseAsync(string app, Editor editor, CancellationToken cancellationToken)
        {
            var rows = await GetCachedRowsAsync(app, cancellationToken);
            var general = GeneralOf(rows);
            var company = CompanyOf(rows, editor.CompanyId);
            var effective = Merge(general, company);
            var model = await ReadModelAsync(await _appModelService.ResolveAsync(app, editor.CompanyId, cancellationToken), cancellationToken);

            return new AiAppAnswerSettingsResponse(
                app,
                editor.IsSystemAdmin,
                editor.CanEditCompany,
                model.CanSearchWeb,
                model.CanTurnOffThinking,
                general,
                company,
                effective,
                AiAnswerSettingBounds.Default,
                BuildEffortOptions(effective, model));
        }

        private static void Validate(AiAnswerSettingValues values)
        {
            var bounds = AiAnswerSettingBounds.Default;
            if (values.MaxWebSearches is { } searches && (searches < 1 || searches > bounds.MaxWebSearches))
                throw AppErrors.AiAnswerSettingInvalid($"Arama sayısı 1 ile {bounds.MaxWebSearches} arasında olmalı.");
            if (values.MaxWebPages is { } pages && (pages < 0 || pages > bounds.MaxWebPages))
                throw AppErrors.AiAnswerSettingInvalid($"Açılacak sayfa sayısı 0 ile {bounds.MaxWebPages} arasında olmalı.");
            if (values.MaxCreditsPerQuestion is { } credits && (credits <= 0 || credits > bounds.MaxCreditsPerQuestion || decimal.Round(credits, 2) != credits))
                throw AppErrors.AiAnswerSettingInvalid($"Soru başına kredi 0'dan büyük, en fazla {bounds.MaxCreditsPerQuestion:0} ve en çok iki ondalıklı olmalı.");

            foreach (var code in new[] { values.DefaultEffort, values.MaxEffort })
                if (!string.IsNullOrWhiteSpace(code) && AiAnswerEfforts.Find(code) is null)
                    throw AppErrors.AiAnswerSettingInvalid("Geçerli bir düşünme düzeyi seçin.");
        }

        private async Task<IReadOnlyList<SettingRow>> GetCachedRowsAsync(string app, CancellationToken cancellationToken) =>
            await _cache.GetOrCreateAsync(RowsCacheKeyPrefix + app, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = _cacheDuration;
                return (IReadOnlyList<SettingRow>)await _settingRepository
                    .GetWhere(s => s.AppCode == app, tracking: false)
                    .Select(s => new SettingRow(
                        s.CompanyId,
                        new AiAnswerSettingValues(
                            s.IsWebSearchEnabled, s.MaxWebSearches, s.MaxWebPages, s.MaxCreditsPerQuestion, s.DefaultEffort, s.MaxEffort,
                            s.IsThinkingEnabled)))
                    .ToListAsync(cancellationToken);
            }) ?? [];

        private static string ValidateApp(string? appCode)
        {
            var code = appCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code) || !AiAnswerApps.All.Contains(code))
                throw AppErrors.AiAnswerSettingInvalid("Geçerli bir uygulama seçin.");
            return code;
        }

        private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await _userRepository
                .GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);
            if (companyId is not { } id || id == Guid.Empty)
                throw AppErrors.CompanyAccessDenied;

            return id;
        }

        private async Task<Editor> GetEditorAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var isSystemAdmin = await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
            return new Editor(companyId, isSystemAdmin, isSystemAdmin || await _roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken));
        }
    }
}
