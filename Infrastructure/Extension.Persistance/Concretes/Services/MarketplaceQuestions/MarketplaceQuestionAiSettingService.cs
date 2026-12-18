using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Application.DTOs.BackgroundJobs;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Şirketin Soru &amp; Cevap AI ayarı: varsayılan ton, uzunluk ve cevap sonu metni (dbo.MarketplaceQuestionAiSettings,
/// şirket başına tek satır) ve pazaryerine göre otomatik cevaplama (dbo.MarketplaceQuestionAiChannelSettings). Model uygulamanın AI
/// Ayarları'ndadır (dbo.AiAppModelSettings); pazaryerine eşleştirilen model (dbo.MarketplaceQuestionAiModelMappings)
/// istisna olarak onun yerine geçer. İkisi de yoksa otomatik cevaplama açılamaz. Şirket her zaman istek yapan
/// kullanıcının şirketidir.
/// </summary>
public sealed class MarketplaceQuestionAiSettingService(
    IMarketplaceQuestionAiSettingRepository settingRepository,
    IMarketplaceQuestionAiChannelSettingRepository channelRepository,
    IMarketplaceQuestionAiModelMappingRepository mappingRepository,
    IMarketplaceQuestionRepository questionRepository,
    IMarketplaceQuestionAiDraftRepository draftRepository,
    IMarketplaceQuestionSyncService syncService,
    IEnumerable<IMarketplaceQuestionAnswerSender> answerSenders,
    IUserRepository userRepository,
    IBackgroundJobRepository backgroundJobRepository,
    IAiChatContextService aiContextService,
    IAiAppModelService appModelService,
    IMarketplaceQuestionSiteProductReader siteProductReader,
    IConversationComplaintRecorder complaintRecorder,
    IOptions<MarketplaceQuestionAutoAnswerOptions> autoAnswerOptions) : IMarketplaceQuestionAiSettingService
{

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAiSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        return await BuildResponseAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAiSettingsResponse> SaveAsync(Guid userId, SaveMarketplaceQuestionAiSettingsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await GetCompanyIdAsync(userId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.DefaultTone) && !MarketplaceQuestionAiPromptBuilder.IsKnownTone(request.DefaultTone.Trim()))
            throw AppErrors.MarketplaceQuestionInvalidRequest($"'{request.DefaultTone}' geçerli bir ton değil.");
        if (!string.IsNullOrWhiteSpace(request.DefaultLength) && !MarketplaceQuestionAiPromptBuilder.IsKnownLength(request.DefaultLength.Trim()))
            throw AppErrors.MarketplaceQuestionInvalidRequest($"'{request.DefaultLength}' geçerli bir cevap uzunluğu değil.");

        var footer = MarketplaceQuestionAiPromptBuilder.NormalizeAnswerFooter(request.AnswerFooter);
        if (footer is not null && MarketplaceQuestionAiPromptBuilder.FindAnswerFooterViolation(footer) is { } footerViolation)
            throw AppErrors.MarketplaceQuestionInvalidRequest(footerViolation);

        // Pazaryeri ayarları önce doğrulanır; biri hatalıysa hiçbir şey kaydedilmez.
        var channels = (await GetCompanyChannelsAsync(companyId, cancellationToken)).ToDictionary(c => c.CompanyExtensionId);
        var channelRequests = request.Channels ?? [];
        var validated = new List<(SaveMarketplaceQuestionAiChannelSettingRequest Request, List<string> Categories, List<string>? AlwaysSend)>();
        foreach (var channel in channelRequests)
        {
            if (!channels.TryGetValue(channel.CompanyExtensionId, out var info))
                throw AppErrors.MarketplaceQuestionAccessDenied;

            var categories = NormalizeCategories(channel.AutoAnswerCategories, info.ProviderName);
            if (channel.IsAutoAnswerEnabled && !info.HasAiModel)
                throw AppErrors.MarketplaceQuestionInvalidRequest($"{info.ProviderName} için AI modeli tanımlanmadığından otomatik cevaplama açılamaz; uygulama yöneticisine başvurun.");
            if (channel.IsAutoAnswerEnabled && !info.CanSendAnswer)
                throw AppErrors.MarketplaceQuestionInvalidRequest($"{info.ProviderName} sorularına panelden cevap gönderilemediği için otomatik cevaplama açılamaz.");

            // Konu seçilmemesi geçerlidir: AI cevapları hazırlar, hepsi onay bekler.
            validated.Add((channel, categories,
                channel.AlwaysSendCategories is null ? null : NormalizeCategories(channel.AlwaysSendCategories, info.ProviderName)));
        }

        var now = DateTime.UtcNow;
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (setting is null)
        {
            setting = new MarketplaceQuestionAiSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await settingRepository.AddAsync(setting);
        }

        // Uzunluk gönderilmediyse (eski ekran) kayıtlı değer korunur.
        (setting.DefaultTone, setting.DefaultLength) = MarketplaceQuestionAiPromptBuilder.ResolveStyle(
            request.DefaultTone, request.DefaultLength, null, setting.DefaultLength);
        // Gönderilmediyse (eski ekran) kayıtlı metin korunur; boş metin kaldırır.
        if (request.AnswerFooter is not null)
            setting.AnswerFooter = footer;
        if (request.AddFooterToManualAnswers is { } addToManual)
            setting.AddFooterToManualAnswers = addToManual;
        if (request.IsComplaintRecordEnabled is { } recordsComplaints)
            setting.IsComplaintRecordEnabled = recordsComplaints;
        setting.UpdatedDate = now;

        var ids = validated.Select(v => v.Request.CompanyExtensionId).ToList();
        var existing = await channelRepository
            .GetWhere(c => ids.Contains(c.CompanyExtensionId))
            .ToDictionaryAsync(c => c.CompanyExtensionId, cancellationToken);

        foreach (var (channel, categories, alwaysSend) in validated)
        {
            if (!existing.TryGetValue(channel.CompanyExtensionId, out var entity))
            {
                entity = new MarketplaceQuestionAiChannelSetting
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    CompanyExtensionId = channel.CompanyExtensionId,
                    CreatedDate = now
                };
                await channelRepository.AddAsync(entity);
            }

            entity.IsAutoAnswerEnabled = channel.IsAutoAnswerEnabled;
            entity.AutoAnswerCategories = JoinCategories(categories);
            // Gönderilmediyse (eski ekran) kayıtlı değer korunur; otomatik gönderilmeyen konu listede kalmaz.
            entity.AlwaysSendCategories = JoinCategories((alwaysSend ?? ParseCategories(entity.AlwaysSendCategories)).Intersect(categories));
            if (channel.IsTestMode is { } isTestMode)
                entity.IsTestMode = isTestMode;
            entity.UpdatedDate = now;
        }

        await settingRepository.SaveChangesAsync();
        return await BuildResponseAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionSiteSettingsResponse> GetSiteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        return await BuildSiteResponseAsync(companyId, setting, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionSiteSettingsResponse> SaveSiteAsync(Guid userId, SaveMarketplaceQuestionSiteSettingsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var mode = request.LookupMode?.Trim();
        if (!string.IsNullOrEmpty(mode) && !MarketplaceQuestionSiteLookupModes.IsKnown(mode))
            throw AppErrors.MarketplaceQuestionInvalidRequest($"'{request.LookupMode}' geçerli bir seçenek değil.");
        if (request.CompanyExtensionId is { } siteId
            && (await siteProductReader.GetSitesAsync(companyId, cancellationToken)).All(s => s.CompanyExtensionId != siteId))
            throw AppErrors.MarketplaceQuestionInvalidRequest("Seçilen site bulunamadı; sitenizi Eklentiler ekranından bağlayın.");

        var now = DateTime.UtcNow;
        var setting = await settingRepository.GetWhere(s => s.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        if (setting is null)
        {
            setting = new MarketplaceQuestionAiSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await settingRepository.AddAsync(setting);
        }

        setting.SiteCompanyExtensionId = request.CompanyExtensionId;
        if (!string.IsNullOrEmpty(mode))
            setting.SiteLookupMode = mode;
        setting.UpdatedDate = now;

        await settingRepository.SaveChangesAsync();
        return await BuildSiteResponseAsync(companyId, setting, cancellationToken);
    }

    /// <summary>Seçili site listede yoksa (eklenti silindi) seçim boş döner; ekran "Kullanma"yı gösterir.</summary>
    private async Task<MarketplaceQuestionSiteSettingsResponse> BuildSiteResponseAsync(
        Guid companyId, MarketplaceQuestionAiSetting? setting, CancellationToken cancellationToken)
    {
        var sites = await siteProductReader.GetSitesAsync(companyId, cancellationToken);
        var selected = setting?.SiteCompanyExtensionId is { } siteId && sites.Any(s => s.CompanyExtensionId == siteId) ? siteId : (Guid?)null;
        var mode = MarketplaceQuestionSiteLookupModes.IsKnown(setting?.SiteLookupMode) ? setting!.SiteLookupMode : MarketplaceQuestionSiteLookupModes.Missing;
        return new MarketplaceQuestionSiteSettingsResponse(selected, mode, sites);
    }

    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionAiProviderOption>> GetModelOptionsAsync(CancellationToken cancellationToken = default)
    {
        var providers = await aiContextService.GetActiveProvidersAsync(cancellationToken);
        var options = new List<MarketplaceQuestionAiProviderOption>(providers.Count);
        foreach (var provider in providers)
        {
            var models = await aiContextService.GetModelsAsync(provider.Id, cancellationToken);
            if (models.Count == 0)
                continue;

            options.Add(new MarketplaceQuestionAiProviderOption(
                provider.Id,
                provider.Name,
                models.Select(m => new MarketplaceQuestionAiModelOption(m.Id, m.ModelCode, m.InputPrice, m.OutputPrice)).ToList()));
        }

        return options;
    }

    /// <inheritdoc />
    public Task<List<Guid>> GetAutoAnswerCompanyIdsAsync(CancellationToken cancellationToken = default)
    {
        var mappings = mappingRepository.GetAll(tracking: false);
        return channelRepository
            .GetWhere(c => c.IsAutoAnswerEnabled, tracking: false)
            .Where(c => mappings.Any(m => m.ExtensionId == c.CompanyExtension.ExtensionId))
            .Select(c => c.CompanyId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>Virgülle saklanan konu listesini okur.</summary>
    internal static List<string> ParseCategories(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>Konular sabit sırada saklanır; ekranda ve karşılaştırmada fark çıkmaz.</summary>
    private static string JoinCategories(IEnumerable<string> categories)
    {
        var selected = categories.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return string.Join(",", MarketplaceQuestionAiCategories.AutoAnswerable.Where(selected.Contains));
    }

    private async Task<MarketplaceQuestionAiSettingsResponse> BuildResponseAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        var channelSettings = await channelRepository
            .GetWhere(c => c.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(c => c.CompanyExtensionId, cancellationToken);

        // Test modu kapatılırken gönderilip gönderilmeyeceği sorulur; yalnız hâlâ cevaplanabilir sorular sayılır.
        var pendingTestDrafts = await questionRepository
            .GetWhere(q => q.CompanyId == companyId, tracking: false)
            .WhereTestDraftPending(draftRepository.GetAll(tracking: false), DateTime.UtcNow)
            .GroupBy(q => q.CompanyExtensionId)
            .Select(g => new { CompanyExtensionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CompanyExtensionId, x => x.Count, cancellationToken);

        var channels = (await GetCompanyChannelsAsync(companyId, cancellationToken))
            .Select(c =>
            {
                channelSettings.TryGetValue(c.CompanyExtensionId, out var cs);
                return new MarketplaceQuestionAiChannelSettingResponse(
                    c.CompanyExtensionId,
                    c.ProviderCode,
                    c.ProviderName,
                    c.ProviderPhotoUrl,
                    c.IsCompanyEnabled,
                    c.CanSendAnswer,
                    c.HasAiModel,
                    cs?.IsAutoAnswerEnabled ?? false,
                    cs is null ? [.. MarketplaceQuestionAiCategories.AutoAnswerable] : ParseCategories(cs.AutoAnswerCategories),
                    cs?.IsTestMode ?? false,
                    pendingTestDrafts.GetValueOrDefault(c.CompanyExtensionId),
                    ParseCategories(cs?.AlwaysSendCategories));
            })
            .ToList();

        var job = await backgroundJobRepository
            .GetWhere(j => j.Code == BackgroundJobCodes.MarketplaceQuestionAutoAnswer, tracking: false)
            .Select(j => new { j.IsEnabled, j.IntervalSeconds })
            .FirstOrDefaultAsync(cancellationToken);

        // İş satırı ilk çalışmada açılır; o zamana kadar ilk kurulum değerleri gösterilir.
        var defaults = autoAnswerOptions.Value;
        var intervalMinutes = Math.Max(1, (job?.IntervalSeconds ?? defaults.PollSeconds) / 60);

        var (tone, length) = MarketplaceQuestionAiPromptBuilder.ResolveStyle(null, null, setting?.DefaultTone, setting?.DefaultLength);
        var footer = MarketplaceQuestionAiPromptBuilder.NormalizeAnswerFooter(setting?.AnswerFooter);
        // Ayar satırı yoksa şikâyet kaydı açıktır (cevap servisiyle aynı kural).
        var recordsComplaints = setting?.IsComplaintRecordEnabled ?? true;
        var complaintTypes = recordsComplaints ? await complaintRecorder.GetActiveTypeNamesAsync(companyId, cancellationToken) : null;
        return new MarketplaceQuestionAiSettingsResponse(
            setting is not null,
            tone,
            length,
            channels,
            intervalMinutes,
            job?.IsEnabled ?? defaults.Enabled,
            MarketplaceQuestionAiPromptBuilder.BuildFixedInstructions(
                tone, length,
                MarketplaceQuestionAiPromptBuilder.AiMaxAnswerLength(MarketplaceQuestionAiPromptBuilder.DefaultMaxAnswerLength, footer),
                footer,
                complaintTypes),
            footer,
            MarketplaceQuestionAiPromptBuilder.MaxAnswerFooterLength,
            setting?.AddFooterToManualAnswers ?? false,
            recordsComplaints);
    }

    private sealed record CompanyChannel(Guid CompanyExtensionId, string ProviderCode, string ProviderName, string? ProviderPhotoUrl, bool IsCompanyEnabled, bool CanSendAnswer, bool HasAiModel);

    /// <summary>
    /// Şirkete bağlı, soru aktarımı desteklenen pazaryerleri ve kullanılabilir modelleri var mı (pazaryerine eşleştirilen
    /// model ya da uygulamanın modeli).
    /// </summary>
    private async Task<List<CompanyChannel>> GetCompanyChannelsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var providers = await syncService.GetProvidersAsync(companyId, cancellationToken);
        var mapped = (await mappingRepository.GetAll(tracking: false).Select(m => m.ExtensionId).ToListAsync(cancellationToken)).ToHashSet();
        var hasAppModel = await appModelService.ResolveAsync(KnowledgeBaseApps.MarketplaceQuestions, companyId, cancellationToken) is not null;
        return providers
            .Where(p => p.CompanyExtensionId is not null)
            .Select(p => new CompanyChannel(
                p.CompanyExtensionId!.Value,
                p.ProviderCode,
                p.ProviderName,
                p.ProviderPhotoUrl,
                p.IsCompanyEnabled,
                answerSenders.Any(s => string.Equals(s.ProviderCode, p.ProviderCode, StringComparison.OrdinalIgnoreCase)),
                hasAppModel || mapped.Contains(p.ExtensionId)))
            .ToList();
    }

    private static List<string> NormalizeCategories(List<string>? categories, string channelName)
    {
        var result = (categories ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        var invalid = result.Except(MarketplaceQuestionAiCategories.AutoAnswerable).ToList();
        if (invalid.Count > 0)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"{channelName}: otomatik cevaplanamayan konu: {string.Join(", ", invalid)}.");
        return result;
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        return companyId ?? throw AppErrors.MarketplaceQuestionAccessDenied;
    }
}
