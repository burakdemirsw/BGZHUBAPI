using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Common;
using Application.Services;
using Application.Services.BackgroundJobs;
using Domain.Exceptions;
using Extension.Application.DTOs.BackgroundJobExtensionSettings;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Domain.Entities;
using Extension.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Pazaryeri sorularını şirket + pazaryeri (CompanyExtension) bazında çeker ve yazar.
///
/// Takip dbo.MarketplaceQuestionSyncStates'tedir: her hedef kendi aralığında çalışır, kaldığı yeri tutar ve
/// taranırken kilitlenir (birden fazla sunucu aynı hedefi aynı anda taramaz). Sağlayıcı sorgusu veya yazma patlarsa
/// kaldığı yer ilerlemez, hedef artan beklemeyle yeniden denenir. Durum satırı change tracker'dan bağımsız
/// (ExecuteUpdate) yazılır; böylece yazma hatası sonrasında da hata izi kaybolmaz.
/// </summary>
public sealed class MarketplaceQuestionSyncService : IMarketplaceQuestionSyncService
{
    private const int MaxSyncIntervalMinutes = 1440;
    private const int MaxBackoffMultiplier = 8;
    private const int MaxErrorMessageLength = 2000;

    /// <summary>Elle tetiklenen senkronda verilebilecek en geniş tarih aralığı (gün).</summary>
    private const int MaxManualSyncDays = 7;

    /// <summary>
    /// Aynı pazaryeri hesabı, taramayı kim başlatırsa başlatsın (senkron işi, otomatik cevaplama, elle çekme, yeniden senkron)
    /// bundan sık taranmaz; pazaryerinin istek sınırına takılmasın (kullanıcı kararı, 2026-12-22).
    /// </summary>
    private static readonly TimeSpan MinSyncGap = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Açık soruların en eski açık sorudan yeniden okunduğu son başarılı tarama (bağlantı başına). Bellekte tutulur: uygulama
    /// yeniden başlayınca ilk tarama yenilemeyi yapar, sonra <see cref="MarketplaceQuestionSyncOptions.OpenQuestionRefreshMinutes"/>'ta bir.
    /// </summary>
    private static readonly ConcurrentDictionary<Guid, DateTime> LastOpenQuestionRefresh = new();

    private readonly IMarketplaceQuestionRepository _questionRepository;
    private readonly IMarketplaceQuestionStatusMappingRepository _statusMappingRepository;
    private readonly IMarketplaceQuestionSyncStateRepository _syncStateRepository;
    private readonly ICompanyExtensionRepository _companyExtensionRepository;
    private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
    private readonly IReadOnlyDictionary<string, IMarketplaceQuestionSourceAdapter> _adapters;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackgroundJobService _backgroundJobService;
    private readonly IBackgroundJobExtensionSettingService _jobExtensionSettingService;
    private readonly IMarketplaceQuestionPushNotifier _pushNotifier;
    private readonly IEnumerable<IMarketplaceQuestionChangeListener> _changeListeners;
    private readonly ISubscriptionServiceGate _serviceGate;
    private readonly MarketplaceQuestionSyncOptions _defaultOptions;

    // appsettings + dbo.BackgroundJobSettings birleşimi; scope boyunca bir kez çözülür.
    private MarketplaceQuestionSyncOptions? _options;
    private readonly ILogger<MarketplaceQuestionSyncService> _logger;

    public MarketplaceQuestionSyncService(
        IMarketplaceQuestionRepository questionRepository,
        IMarketplaceQuestionStatusMappingRepository statusMappingRepository,
        IMarketplaceQuestionSyncStateRepository syncStateRepository,
        ICompanyExtensionRepository companyExtensionRepository,
        IExtensionDefinitionRepository extensionDefinitionRepository,
        IEnumerable<IMarketplaceQuestionSourceAdapter> adapters,
        IServiceScopeFactory scopeFactory,
        IBackgroundJobService backgroundJobService,
        IBackgroundJobExtensionSettingService jobExtensionSettingService,
        IMarketplaceQuestionPushNotifier pushNotifier,
        IEnumerable<IMarketplaceQuestionChangeListener> changeListeners,
        ISubscriptionServiceGate serviceGate,
        IOptions<MarketplaceQuestionSyncOptions> options,
        ILogger<MarketplaceQuestionSyncService> logger)
    {
        _questionRepository = questionRepository;
        _statusMappingRepository = statusMappingRepository;
        _syncStateRepository = syncStateRepository;
        _companyExtensionRepository = companyExtensionRepository;
        _extensionDefinitionRepository = extensionDefinitionRepository;
        _adapters = adapters.ToDictionary(a => a.ProviderCode.ToLowerInvariant());
        _scopeFactory = scopeFactory;
        _backgroundJobService = backgroundJobService;
        _jobExtensionSettingService = jobExtensionSettingService;
        _pushNotifier = pushNotifier;
        _changeListeners = changeListeners;
        _serviceGate = serviceGate;
        _defaultOptions = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionProviderResponse>> GetProvidersAsync(Guid? companyId = null, CancellationToken cancellationToken = default)
    {
        // Desteklenen sağlayıcıyı adaptör belirler; ad/logo/aktiflik tanım tablosundan gelir.
        var providerCodes = _adapters.Keys.ToList();

        var definitions = await _extensionDefinitionRepository
            .GetWhere(d => d.IsActive && providerCodes.Contains(d.Code), tracking: false)
            .OrderBy(d => d.Name)
            .Select(d => new { d.Id, d.Code, d.Name, d.PhotoUrl })
            .ToListAsync(cancellationToken);

        var companyExtensions = new Dictionary<Guid, (Guid Id, bool IsEnabled)>();
        if (companyId is { } id && id != Guid.Empty)
        {
            var rows = await _companyExtensionRepository
                .GetWhere(ce => ce.CompanyId == id, tracking: false)
                .Select(ce => new { ce.Id, ce.ExtensionId, ce.IsEnabled })
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
                companyExtensions[row.ExtensionId] = (row.Id, row.IsEnabled);
        }

        return definitions
            .Select(d =>
            {
                var hasCompanyExtension = companyExtensions.TryGetValue(d.Id, out var companyExtension);
                return new MarketplaceQuestionProviderResponse(
                    d.Id, d.Code, d.Name, d.PhotoUrl,
                    hasCompanyExtension ? companyExtension.Id : null,
                    hasCompanyExtension && companyExtension.IsEnabled);
            })
            .ToList();
    }

    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionSyncResult>> SyncCompanyAsync(MarketplaceQuestionSyncRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.CompanyId == Guid.Empty)
            throw AppErrors.MarketplaceQuestionInvalidRequest("CompanyId zorunludur.");
        if (request.EndDate.HasValue && !request.StartDate.HasValue)
            throw AppErrors.MarketplaceQuestionInvalidRequest("EndDate yalnızca StartDate ile birlikte verilebilir.");
        if (request.StartDate > (request.EndDate ?? DateTime.UtcNow))
            throw AppErrors.MarketplaceQuestionInvalidRequest("StartDate, EndDate değerinden büyük olamaz.");
        if ((request.EndDate ?? DateTime.UtcNow) - request.StartDate > TimeSpan.FromDays(MaxManualSyncDays))
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Tarih aralığı en fazla {MaxManualSyncDays} gün olabilir.");

        var providerCode = string.IsNullOrWhiteSpace(request.ProviderCode) ? null : request.ProviderCode.Trim().ToLowerInvariant();
        if (providerCode is not null && !_adapters.ContainsKey(providerCode))
            throw AppErrors.MarketplaceQuestionProviderNotSupported(providerCode);

        var targets = await ResolveTargetsAsync(request.CompanyId, providerCode, cancellationToken);
        if (targets.Count == 0)
            throw AppErrors.MarketplaceQuestionExtensionNotEnabled(providerCode ?? "pazaryeri");

        await EnsureStatesAsync(targets, cancellationToken);

        var targetIds = targets.Select(t => t.CompanyExtensionId).ToList();
        var states = await _syncStateRepository
            .GetWhere(s => targetIds.Contains(s.CompanyExtensionId), tracking: false)
            .Select(s => new { s.Id, s.CompanyExtensionId })
            .ToListAsync(cancellationToken);

        var results = new List<MarketplaceQuestionSyncResult>();
        foreach (var target in targets)
        {
            var stateId = states.First(s => s.CompanyExtensionId == target.CompanyExtensionId).Id;

            // Her hedef kendi scope'unda (ayrı DbContext) taranır: bir hedefin yazma hatası diğerini bozmaz.
            using var scope = _scopeFactory.CreateScope();
            var syncService = scope.ServiceProvider.GetRequiredService<IMarketplaceQuestionSyncService>();
            var result = await syncService.SyncStateAsync(stateId, request.StartDate, request.EndDate, cancellationToken);

            if (result is null)
            {
                var now = DateTime.UtcNow;
                result = new MarketplaceQuestionSyncResult(target.CompanyId, target.CompanyExtensionId, target.ProviderCode,
                    now, now, 0, 0, 0, 0, false, "Bu pazaryeri şu an başka bir taramada.");
            }

            results.Add(result);
        }

        return results;
    }

    /// <inheritdoc />
    public async Task EnsureSyncStatesAsync(CancellationToken cancellationToken = default)
    {
        var targets = await ResolveTargetsAsync(null, null, cancellationToken);
        await EnsureStatesAsync(targets, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetDueSyncStateIdsAsync(int maxCount, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        // Aboneliği biten şirketin sırası ilerlemez: yenilenince kaldığı yerden devam eder.
        var stoppedCompanyIds = await _serviceGate.GetStoppedCompanyIdsAsync(AppCodes.MarketplaceQuestions, cancellationToken);
        var due = await _syncStateRepository
            .GetWhere(s => s.IsEnabled
                && !stoppedCompanyIds.Contains(s.CompanyId)
                && s.NextRunDate <= now
                && (s.LockedUntil == null || s.LockedUntil < now)
                && s.CompanyExtension.IsEnabled
                && s.CompanyExtension.Extension.IsActive, tracking: false)
            .OrderBy(s => s.NextRunDate)
            .Select(s => new { s.Id, Target = new CompanyExtensionTarget(s.CompanyExtensionId, s.CompanyId, s.CompanyExtension.ExtensionId) })
            .ToListAsync(cancellationToken);

        // Yalnızca otomatik çekimi açık olanlar taranır (IsCompanySyncEnabled).
        var autoSync = await ResolveCompanyAutoSyncAsync(due.Select(d => d.Target).ToList(), cancellationToken);
        return due
            .Where(d => autoSync[d.Target.CompanyExtensionId])
            .Take(Math.Max(1, maxCount))
            .Select(d => d.Id)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionSyncResult?> SyncStateAsync(Guid syncStateId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        if (!await TryLockAsync(syncStateId, cancellationToken))
            return null;

        var state = await _syncStateRepository
            .GetWhere(s => s.Id == syncStateId, tracking: false)
            .Include(s => s.CompanyExtension).ThenInclude(ce => ce.Extension)
            .FirstOrDefaultAsync(cancellationToken);

        var providerCode = state?.CompanyExtension.Extension.Code.ToLowerInvariant();
        if (state is null || providerCode is null || !_adapters.ContainsKey(providerCode))
        {
            await ReleaseLockAsync(syncStateId);
            return null;
        }

        var sinceLastRun = DateTime.UtcNow - state.LastRunDate;
        if (sinceLastRun < MinSyncGap)
        {
            await ReleaseLockAsync(syncStateId);
            var now = DateTime.UtcNow;
            var waitSeconds = Math.Max(1, (int)Math.Ceiling((MinSyncGap - sinceLastRun.Value).TotalSeconds));
            return new MarketplaceQuestionSyncResult(state.CompanyId, state.CompanyExtensionId, providerCode, now, now, 0, 0, 0, 0, true,
                $"Bu pazaryeri az önce tarandı; istek sınırına takılmamak için aynı hesap dakikada en fazla bir kez taranır. {waitSeconds} saniye sonra yeniden deneyin.");
        }

        var target = new SyncTarget(state.CompanyId, state.CompanyExtensionId, state.CompanyExtension.ExtensionId, providerCode);
        return await RunLockedAsync(state, target, startDate, endDate, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PagedResult<MarketplaceQuestionSyncStateResponse>> GetSyncStatesPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 200);

        var query = _syncStateRepository.GetWhere(s => request.CompanyId == Guid.Empty || s.CompanyId == request.CompanyId, tracking: false);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(s => s.CompanyExtension.Extension.Code.Contains(term) || (s.LastErrorMessage != null && s.LastErrorMessage.Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(s => s.CompanyId).ThenBy(s => s.CompanyExtension.Extension.Code)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new MarketplaceQuestionSyncStateResponse(
                s.Id,
                s.CompanyId,
                s.CompanyExtensionId,
                s.CompanyExtension.ExtensionId,
                s.CompanyExtension.Extension.Code,
                s.IsEnabled,
                s.SyncIntervalMinutes,
                s.LastSyncedDate,
                s.LastRunDate,
                s.NextRunDate,
                s.LastRunStatus,
                s.LastErrorMessage,
                s.LastFetchedCount,
                s.LastCreatedCount,
                s.LastUpdatedCount,
                s.ConsecutiveFailureCount,
                false))
            .ToListAsync(cancellationToken);

        var autoSync = await ResolveCompanyAutoSyncAsync(
            items.Select(i => new CompanyExtensionTarget(i.CompanyExtensionId, i.CompanyId, i.ExtensionId)).ToList(), cancellationToken);
        items = items.Select(i => i with { IsCompanyAutoSyncEnabled = autoSync[i.CompanyExtensionId] }).ToList();

        return PagedResult<MarketplaceQuestionSyncStateResponse>.Create(items, pageNumber, pageSize, totalCount);
    }

    /// <inheritdoc />
    public async Task UpdateSyncStateAsync(Guid companyExtensionId, UpdateMarketplaceQuestionSyncStateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.SyncIntervalMinutes is < 1 or > MaxSyncIntervalMinutes)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"SyncIntervalMinutes 1 ile {MaxSyncIntervalMinutes} arasında olmalıdır.");

        var state = await _syncStateRepository.GetSingleAsync(s => s.CompanyExtensionId == companyExtensionId);
        if (state is null)
        {
            // Henüz taranmamış hedef için durum satırı burada açılır; hedef soru desteği olan bir pazaryeri olmalıdır.
            var target = (await ResolveTargetsAsync(null, null, cancellationToken)).FirstOrDefault(t => t.CompanyExtensionId == companyExtensionId)
                ?? throw AppErrors.MarketplaceQuestionSyncStateNotFound;

            state = NewState(target, (await GetOptionsAsync(cancellationToken)).DefaultIntervalMinutes, DateTime.UtcNow);
            await _syncStateRepository.AddAsync(state);
        }

        var now = DateTime.UtcNow;
        if (request.IsEnabled && !state.IsEnabled)
            state.NextRunDate = now;

        state.IsEnabled = request.IsEnabled;
        state.SyncIntervalMinutes = request.SyncIntervalMinutes ?? state.SyncIntervalMinutes;
        state.UpdatedDate = now;
        await _syncStateRepository.SaveChangesAsync();
    }

    // ══════════════════════════════════════════════════════════════
    // Tarama
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Kilitli hedefi tarar ve sonucu durum satırına yazar. Açık pencere (StartDate) verildiyse kaldığı yer değişmez.
    /// </summary>
    private async Task<MarketplaceQuestionSyncResult> RunLockedAsync(
        MarketplaceQuestionSyncState state, SyncTarget target, DateTime? explicitStart, DateTime? explicitEnd, CancellationToken cancellationToken)
    {
        var adapter = _adapters[target.ProviderCode];
        var now = DateTime.UtcNow;
        var isExplicit = explicitStart.HasValue;
        var interval = TimeSpan.FromMinutes(Math.Max(1, state.SyncIntervalMinutes));
        var scan = new ScanResult();

        try
        {
            var (windowStart, windowEnd, isOpenRefresh) = await ResolveWindowAsync(state, target, adapter, explicitStart, explicitEnd, now, cancellationToken);
            await ScanAsync(adapter, target, windowStart, windowEnd, now, scan, cancellationToken);
            if (isOpenRefresh)
                LastOpenQuestionRefresh[target.CompanyExtensionId] = now;

            // Sınıra takılan tarama son işlenen sorudan devam eder ve bir dakika sonra yeniden sıraya girer.
            var lastSyncedDate = isExplicit ? state.LastSyncedDate : scan.IsTruncated ? scan.LastProcessedDate ?? windowStart : windowEnd;
            var nextRunDate = isExplicit ? state.NextRunDate : scan.IsTruncated ? now + MinSyncGap : now + interval;

            await _syncStateRepository
                .GetWhere(s => s.Id == state.Id, tracking: false)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(s => s.LastSyncedDate, lastSyncedDate)
                    .SetProperty(s => s.LastRunDate, now)
                    .SetProperty(s => s.NextRunDate, nextRunDate)
                    .SetProperty(s => s.LastRunStatus, (byte)MarketplaceQuestionSyncRunStatus.Success)
                    .SetProperty(s => s.LastErrorMessage, (string?)null)
                    .SetProperty(s => s.LastFetchedCount, scan.FetchedCount)
                    .SetProperty(s => s.LastCreatedCount, scan.CreatedCount)
                    .SetProperty(s => s.LastUpdatedCount, scan.UpdatedCount)
                    .SetProperty(s => s.ConsecutiveFailureCount, 0)
                    .SetProperty(s => s.LockedUntil, (DateTime?)null)
                    .SetProperty(s => s.UpdatedDate, now), CancellationToken.None);

            _logger.LogInformation("Pazaryeri soru senkronu tamamlandı. Company={CompanyId}, Provider={Provider}, Fetched={Fetched}, Created={Created}, Updated={Updated}, Failed={Failed}",
                target.CompanyId, target.ProviderCode, scan.FetchedCount, scan.CreatedCount, scan.UpdatedCount, scan.FailedCount);

            // Yeni soru bildirimi: ilk taramada (geçmiş sorular gelir) ve tarih aralığı verilen elle taramada gönderilmez.
            if (!isExplicit && state.LastSyncedDate is not null && scan.CreatedIds.Count > 0)
                await _pushNotifier.NotifyNewQuestionsAsync(target.CompanyId, target.CompanyExtensionId, scan.CreatedIds, cancellationToken);

            return new MarketplaceQuestionSyncResult(target.CompanyId, target.CompanyExtensionId, target.ProviderCode, windowStart, windowEnd,
                scan.FetchedCount, scan.CreatedCount, scan.UpdatedCount, scan.FailedCount, true, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await ReleaseLockAsync(state.Id);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pazaryeri soru senkronu başarısız. Company={CompanyId}, Provider={Provider}, CompanyExtension={CompanyExtensionId}",
                target.CompanyId, target.ProviderCode, target.CompanyExtensionId);

            // Art arda hatada bekleme katlanır (1×, 2×, 4×, 8× aralık). İstek sınırı (429) bağlantı hatası sayılmaz: hesaba ara
            // verilmiştir (MarketplaceRateLimitHandler), bir sonraki tur olağan aralıkta gelir.
            var isRateLimited = IsRateLimited(ex);
            var failures = isRateLimited ? state.ConsecutiveFailureCount : state.ConsecutiveFailureCount + 1;
            var backoff = isRateLimited ? interval : interval * Math.Min(1 << Math.Min(failures - 1, 3), MaxBackoffMultiplier);
            var message = Truncate(ex.Message, MaxErrorMessageLength);

            // Hataya kadar yazılan sorular boşa gitmez: kaldığı yer son işlenen soruya ilerler (geri gitmez); ilk taramada
            // (kaldığı yer yokken) ilerletilmez, yoksa geçmiş sorular sonraki turda yeni soru bildirimi gönderir.
            var lastSyncedDate = !isExplicit && state.LastSyncedDate is { } previous && scan.LastProcessedDate > previous
                ? scan.LastProcessedDate
                : state.LastSyncedDate;

            await _syncStateRepository
                .GetWhere(s => s.Id == state.Id, tracking: false)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(s => s.LastSyncedDate, lastSyncedDate)
                    .SetProperty(s => s.LastRunDate, now)
                    .SetProperty(s => s.NextRunDate, isExplicit ? state.NextRunDate : now + backoff)
                    .SetProperty(s => s.LastRunStatus, (byte)MarketplaceQuestionSyncRunStatus.Error)
                    .SetProperty(s => s.LastErrorMessage, message)
                    .SetProperty(s => s.ConsecutiveFailureCount, failures)
                    .SetProperty(s => s.LockedUntil, (DateTime?)null)
                    .SetProperty(s => s.UpdatedDate, now), CancellationToken.None);

            return new MarketplaceQuestionSyncResult(target.CompanyId, target.CompanyExtensionId, target.ProviderCode, now, now,
                0, 0, 0, 0, false, message);
        }
    }

    /// <summary>
    /// Pencere: kaldığı yer − örtüşme → şimdi (ilk taramada geriye bakma süresi); her tur son başarılı taramadan devam eder.
    /// Pencere soru tarihine uygulanan sağlayıcıda (Trendyol, Beymen) <see cref="MarketplaceQuestionSyncOptions.OpenQuestionRefreshMinutes"/>'ta
    /// bir açık kalan en eski soruya kadar genişletilir (IsOpenRefresh); böylece pazaryeri panelinden cevaplanan ya da kapanan
    /// soruların durumu da güncellenir, ama her tur iki haftayı baştan okumaz.
    /// </summary>
    private async Task<(DateTime Start, DateTime End, bool IsOpenRefresh)> ResolveWindowAsync(
        MarketplaceQuestionSyncState state, SyncTarget target, IMarketplaceQuestionSourceAdapter adapter,
        DateTime? explicitStart, DateTime? explicitEnd, DateTime now, CancellationToken cancellationToken)
    {
        if (explicitStart.HasValue)
            return (explicitStart.Value, explicitEnd ?? now, false);

        var options = await GetOptionsAsync(cancellationToken);
        var lookbackFloor = now.AddDays(-Math.Max(1, options.InitialLookbackDays));
        var start = state.LastSyncedDate?.AddMinutes(-Math.Max(0, options.OverlapMinutes)) ?? lookbackFloor;

        var isOpenRefresh = !adapter.IsModifiedDateWindow
            && (!LastOpenQuestionRefresh.TryGetValue(target.CompanyExtensionId, out var lastRefresh)
                || now - lastRefresh >= TimeSpan.FromMinutes(Math.Max(1, options.OpenQuestionRefreshMinutes)));
        if (isOpenRefresh)
        {
            var oldestOpen = await _questionRepository
                .GetWhere(q => q.CompanyExtensionId == target.CompanyExtensionId && q.Status != null && q.Status.IsOpen, tracking: false)
                .MinAsync(q => (DateTime?)q.QuestionDate, cancellationToken);

            if (oldestOpen < start)
                start = oldestOpen.Value < lookbackFloor ? lookbackFloor : oldestOpen.Value;
        }

        return (start, now, isOpenRefresh);
    }

    /// <summary>
    /// İstek sınırı (429) hatası mı. Trendyol, Hepsiburada ve Beymen servisleri durum kodunu mesaja yazar
    /// ("… API hata: 429 - …"); ara verilmiş hesabın yanıtı da 429'dur.
    /// </summary>
    private static bool IsRateLimited(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests }
                || current.Message.Contains("hata: 429", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Pencereyi tarar; sonuç <paramref name="scan"/>'e yazılır, hata çıkarsa o ana kadarki ilerleme orada kalır.</summary>
    private async Task ScanAsync(
        IMarketplaceQuestionSourceAdapter adapter, SyncTarget target, DateTime windowStart, DateTime windowEnd, DateTime now, ScanResult scan,
        CancellationToken cancellationToken)
    {
        var statusMap = await LoadStatusMapAsync(target.ExtensionId, cancellationToken);
        var unmappedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var maxQuestions = Math.Max(1, (await GetOptionsAsync(cancellationToken)).MaxQuestionsPerRun);

        foreach (var (start, end) in SplitWindow(windowStart, windowEnd, adapter.MaxWindow))
        {
            for (var page = 1; ; page++)
            {
                var sourcePage = await adapter.FetchAsync(target.CompanyId, start, end, page, cancellationToken);
                var questions = sourcePage.Questions.Take(maxQuestions - scan.ProcessedCount).ToList();
                scan.FetchedCount += questions.Count;

                await UpsertPageAsync(target, questions, statusMap, unmappedStatuses, now, scan, cancellationToken);

                if (scan.ProcessedCount >= maxQuestions)
                {
                    scan.IsTruncated = true;
                    return;
                }

                if (!sourcePage.HasMore || sourcePage.Questions.Count == 0)
                    break;
            }
        }

        return;
    }

    /// <summary>
    /// Sayfadaki soruları tek sorguda eşleştirip yazar. Çevirme hatası veren soru atlanır ve sayılır;
    /// veritabanı yazma hatası taramayı durdurur (kaldığı yer ilerlemez).
    /// </summary>
    private async Task UpsertPageAsync(
        SyncTarget target, List<MarketplaceQuestionImport> questions, Dictionary<string, string> statusMap,
        HashSet<string> unmappedStatuses, DateTime now, ScanResult scan, CancellationToken cancellationToken)
    {
        if (questions.Count == 0)
            return;

        var externalIds = questions.Select(q => q.ExternalQuestionId).Distinct().ToList();
        var existing = await _questionRepository
            .GetWhere(q => q.CompanyExtensionId == target.CompanyExtensionId && externalIds.Contains(q.ExternalQuestionId))
            .Include(q => q.Answers)
            .ToDictionaryAsync(q => q.ExternalQuestionId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var changedIds = new List<Guid>();
        foreach (var source in questions)
        {
            scan.ProcessedCount++;
            scan.LastProcessedDate = source.SourceLastModifiedDate ?? source.QuestionDate;

            try
            {
                var statusCode = ResolveStatus(target, source.SourceStatus, statusMap, unmappedStatuses);
                var payloadHash = Sha256Hex(source.PayloadJson);

                if (existing.TryGetValue(source.ExternalQuestionId, out var question))
                {
                    if (question.PayloadHash == payloadHash)
                        continue;

                    Apply(question, source, statusCode, payloadHash, now);
                    scan.UpdatedCount++;
                }
                else
                {
                    question = new MarketplaceQuestion
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = target.CompanyId,
                        CompanyExtensionId = target.CompanyExtensionId,
                        ExternalQuestionId = Truncate(source.ExternalQuestionId, 100)!,
                        CreatedDate = now
                    };
                    Apply(question, source, statusCode, payloadHash, now);
                    await _questionRepository.AddAsync(question);
                    existing[source.ExternalQuestionId] = question;
                    scan.CreatedCount++;
                    scan.CreatedIds.Add(question.Id);
                }
                changedIds.Add(question.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                scan.FailedCount++;
                _logger.LogWarning(ex, "Pazaryeri sorusu çevrilemedi, atlandı. Company={CompanyId}, Provider={Provider}, QuestionId={QuestionId}",
                    target.CompanyId, target.ProviderCode, source.ExternalQuestionId);
            }
        }

        await _questionRepository.SaveChangesAsync();
        if (changedIds.Count == 0)
            return;
        foreach (var listener in _changeListeners)
            listener.OnQuestionsChanged(changedIds);
    }

    private static void Apply(MarketplaceQuestion question, MarketplaceQuestionImport source, string? statusCode, string payloadHash, DateTime now)
    {
        question.QuestionText = source.QuestionText;
        question.Subject = Truncate(source.Subject, 250);
        question.StatusCode = statusCode;
        question.SourceStatus = Truncate(source.SourceStatus, 50);
        question.CustomerName = Truncate(source.CustomerName, 200);
        question.ExternalCustomerId = Truncate(source.ExternalCustomerId, 100);
        question.ProductName = Truncate(source.ProductName, 500);
        question.ProductCode = Truncate(source.ProductCode, 100);
        question.Barcode = Truncate(source.Barcode, 100);
        question.ProductUrl = Truncate(source.ProductUrl, 1000);
        question.ImageUrl = Truncate(source.ImageUrl, 1000);
        question.OrderNumber = Truncate(source.OrderNumber, 100);
        question.IsPublic = source.IsPublic;
        question.QuestionDate = source.QuestionDate;
        question.ExpireDate = source.ExpireDate;
        question.SourceLastModifiedDate = source.SourceLastModifiedDate;
        question.PayloadHash = payloadHash;
        question.LastSyncedDate = now;
        question.UpdatedDate = now;

        ApplyAnswers(question, source.Answers, now);
    }

    /// <summary>
    /// Sağlayıcıdaki cevaplar kimliğiyle (yoksa metniyle) eşlenir. Sağlayıcıda görünmeyen cevap silinmez:
    /// sistem üzerinden verilen cevaplar bu listede olmayabilir. Panelden gönderilip sağlayıcı kimliği alınamamış cevap,
    /// sağlayıcıda aynı metinle görününce o kimliği alır; böylece ikinci kez eklenmez, cevaplayan kullanıcı ve cevabın kaynağı
    /// korunur. Metin boşluk farkı yok sayılarak karşılaştırılır (pazaryeri satır sonu / boşluk değiştirebilir).
    /// </summary>
    private static void ApplyAnswers(MarketplaceQuestion question, List<MarketplaceQuestionAnswerImport> answers, DateTime now)
    {
        foreach (var source in answers)
        {
            var externalId = Truncate(source.ExternalAnswerId, 100);
            var answer = (externalId is not null
                    ? question.Answers.FirstOrDefault(a => a.ExternalAnswerId == externalId)
                    : null)
                ?? FindUnlinkedAnswer(question, source);

            if (answer is null)
            {
                question.Answers.Add(new MarketplaceQuestionAnswer
                {
                    Id = Guid.NewGuid(),
                    QuestionId = question.Id,
                    ExternalAnswerId = externalId,
                    AnswerText = source.AnswerText,
                    AnswerDate = source.AnswerDate,
                    IsRejected = source.IsRejected,
                    RejectReason = Truncate(source.RejectReason, 1000),
                    CreatedDate = now,
                    UpdatedDate = now
                });
                continue;
            }

            answer.ExternalAnswerId ??= externalId;
            answer.AnswerText = source.AnswerText;
            answer.AnswerDate = source.AnswerDate ?? answer.AnswerDate;
            answer.IsRejected = source.IsRejected;
            answer.RejectReason = Truncate(source.RejectReason, 1000);
            answer.UpdatedDate = now;
        }
    }

    /// <summary>
    /// Sağlayıcı kimliği henüz alınmamış, metni aynı cevap. Önce ret durumu aynı olan alınır; yoksa bizim gönderdiğimiz
    /// (reddedilmemiş) cevap sağlayıcıda reddedilmiş görünüyordur, o da eşlenir ki ret kopya cevaba değil asıl cevaba yazılsın.
    /// </summary>
    private static MarketplaceQuestionAnswer? FindUnlinkedAnswer(MarketplaceQuestion question, MarketplaceQuestionAnswerImport source)
    {
        var text = MarketplaceQuestionAnswerSources.NormalizeText(source.AnswerText);
        var candidates = question.Answers
            .Where(a => a.ExternalAnswerId == null && MarketplaceQuestionAnswerSources.NormalizeText(a.AnswerText) == text)
            .ToList();
        return candidates.FirstOrDefault(a => a.IsRejected == source.IsRejected)
            ?? (source.IsRejected ? candidates.FirstOrDefault(a => !a.IsRejected) : null);
    }

    /// <summary>Ham durum eşleme tablosunda yoksa soru durumsuz yazılır; her eksik durum taramada bir kez loglanır.</summary>
    private string? ResolveStatus(SyncTarget target, string? sourceStatus, Dictionary<string, string> statusMap, HashSet<string> unmappedStatuses)
    {
        if (string.IsNullOrWhiteSpace(sourceStatus))
            return null;

        if (statusMap.TryGetValue(sourceStatus.Trim(), out var statusCode))
            return statusCode;

        if (unmappedStatuses.Add(sourceStatus))
        {
            _logger.LogWarning("Pazaryeri soru durumu eşlenemedi; dbo.MarketplaceQuestionStatusMappings'e satır eklenmeli. Provider={Provider}, SourceStatus={SourceStatus}",
                target.ProviderCode, sourceStatus);
        }

        return null;
    }

    private async Task<Dictionary<string, string>> LoadStatusMapAsync(Guid extensionId, CancellationToken cancellationToken)
    {
        var mappings = await _statusMappingRepository
            .GetWhere(m => m.ExtensionId == extensionId, tracking: false)
            .Select(m => new { m.SourceStatus, m.StatusCode })
            .ToListAsync(cancellationToken);

        return mappings
            .GroupBy(m => m.SourceStatus.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().StatusCode, StringComparer.OrdinalIgnoreCase);
    }

    // ══════════════════════════════════════════════════════════════
    // Hedefler, durum satırı ve kilit
    // ══════════════════════════════════════════════════════════════

    /// <summary>Soru adaptörü olan, aktif extension'a bağlı ve açık şirket extension kayıtları.</summary>
    private Task<List<SyncTarget>> ResolveTargetsAsync(Guid? companyId, string? providerCode, CancellationToken cancellationToken)
    {
        var codes = _adapters.Keys.ToList();
        var query = _companyExtensionRepository.GetWhere(ce => ce.IsEnabled && ce.Extension.IsActive && codes.Contains(ce.Extension.Code), tracking: false);

        if (companyId.HasValue)
            query = query.Where(ce => ce.CompanyId == companyId.Value);
        if (providerCode is not null)
            query = query.Where(ce => ce.Extension.Code == providerCode);

        return query
            .Select(ce => new SyncTarget(ce.CompanyId, ce.Id, ce.ExtensionId, ce.Extension.Code.ToLower()))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Durum satırı olmayan hedeflere satır açar. Başka bir örnek aynı anda açtıysa (UNIQUE CompanyExtensionId)
    /// eklenen satırlar geri bırakılır; satır zaten vardır.
    /// </summary>
    private async Task EnsureStatesAsync(List<SyncTarget> targets, CancellationToken cancellationToken)
    {
        if (targets.Count == 0)
            return;

        var targetIds = targets.Select(t => t.CompanyExtensionId).ToList();
        var existingIds = await _syncStateRepository
            .GetWhere(s => targetIds.Contains(s.CompanyExtensionId), tracking: false)
            .Select(s => s.CompanyExtensionId)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var intervalMinutes = (await GetOptionsAsync(cancellationToken)).DefaultIntervalMinutes;
        var newStates = targets
            .Where(t => !existingIds.Contains(t.CompanyExtensionId))
            .Select(t => NewState(t, intervalMinutes, now))
            .ToList();
        if (newStates.Count == 0)
            return;

        await _syncStateRepository.AddRangeAsync(newStates);
        try
        {
            await _syncStateRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _syncStateRepository.RemoveRange(newStates);
            _logger.LogWarning(ex, "Pazaryeri soru senkron durumu açılamadı (başka bir örnek açmış olabilir).");
        }
    }

    private static MarketplaceQuestionSyncState NewState(SyncTarget target, int intervalMinutes, DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            CompanyId = target.CompanyId,
            CompanyExtensionId = target.CompanyExtensionId,
            IsEnabled = true,
            SyncIntervalMinutes = Math.Clamp(intervalMinutes, 1, MaxSyncIntervalMinutes),
            NextRunDate = now,
            CreatedDate = now,
            UpdatedDate = now
        };

    /// <summary>Kilit tek UPDATE ile alınır: yalnızca kilitsiz (veya kilidi süresi dolmuş) satır güncellenir.</summary>
    private async Task<bool> TryLockAsync(Guid syncStateId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var lockedUntil = now.AddMinutes(Math.Max(1, (await GetOptionsAsync(cancellationToken)).LockMinutes));

        var affected = await _syncStateRepository
            .GetWhere(s => s.Id == syncStateId && (s.LockedUntil == null || s.LockedUntil < now), tracking: false)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.LockedUntil, lockedUntil), cancellationToken);

        return affected == 1;
    }

    private Task ReleaseLockAsync(Guid syncStateId) =>
        _syncStateRepository
            .GetWhere(s => s.Id == syncStateId, tracking: false)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.LockedUntil, (DateTime?)null), CancellationToken.None);

    /// <summary>
    /// Hedef başına şirket bazında otomatik çekimin açık olup olmadığı: bağlı extension ayarının şirket değeri → ayar
    /// varsayılanı → iş parametresi (IsCompanySyncEnabled) → appsettings.
    /// </summary>
    private async Task<Dictionary<Guid, bool>> ResolveCompanyAutoSyncAsync(List<CompanyExtensionTarget> targets, CancellationToken cancellationToken)
    {
        var fallback = (await GetOptionsAsync(cancellationToken)).IsCompanySyncEnabled;
        var values = await _jobExtensionSettingService.ResolveCompanyValuesAsync(
            BackgroundJobCodes.MarketplaceQuestionSync, nameof(MarketplaceQuestionSyncOptions.IsCompanySyncEnabled), targets, cancellationToken);

        return values.ToDictionary(v => v.Key, v => ParseBool(v.Value) ?? fallback);
    }

    private static bool? ParseBool(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "true" or "1" => true,
        "false" or "0" => false,
        _ => null
    };

    /// <summary>Senkron ayarları: appsettings değerlerinin üzerine dbo.BackgroundJobSettings uygulanır.</summary>
    private async Task<MarketplaceQuestionSyncOptions> GetOptionsAsync(CancellationToken cancellationToken) =>
        _options ??= await _backgroundJobService.BindSettingsAsync(BackgroundJobCodes.MarketplaceQuestionSync, _defaultOptions, cancellationToken);

    private static IEnumerable<(DateTime Start, DateTime End)> SplitWindow(DateTime start, DateTime end, TimeSpan? maxWindow)
    {
        if (maxWindow is not { } window || window <= TimeSpan.Zero || end - start <= window)
        {
            yield return (start, end);
            yield break;
        }

        for (var windowStart = start; windowStart < end; windowStart += window)
            yield return (windowStart, windowStart + window < end ? windowStart + window : end);
    }

    private static string Sha256Hex(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string? Truncate(string? value, int maxLength)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return trimmed is not null && trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }

    private sealed record SyncTarget(Guid CompanyId, Guid CompanyExtensionId, Guid ExtensionId, string ProviderCode);

    private sealed class ScanResult
    {
        public int FetchedCount { get; set; }
        public int ProcessedCount { get; set; }
        public int CreatedCount { get; set; }
        public int UpdatedCount { get; set; }
        public int FailedCount { get; set; }
        public bool IsTruncated { get; set; }
        public DateTime? LastProcessedDate { get; set; }

        /// <summary>Bu taramada eklenen sorular (yeni soru bildirimi için).</summary>
        public List<Guid> CreatedIds { get; } = [];
    }
}
