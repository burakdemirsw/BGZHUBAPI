using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nden soru cevaplama: AI taslağı, cevabı pazaryerine gönderme ve otomatik cevaplama.
/// Pazaryerine özgü işler adaptörlerdedir (<see cref="IMarketplaceQuestionAnswerSender"/>,
/// <see cref="IMarketplaceQuestionProductContextProvider"/>); bu servis sağlayıcı koduna göre doğru adaptörü seçer.
/// Model pazaryerinin ortak eşleştirmesinden (eşleştirme yoksa AI kullanılamaz), ton ve uzunluk şirketin AI ayarından,
/// mağaza bilgileri ve talimat bölümleri bilgi kaynaklarından gelir.
/// </summary>
public sealed class MarketplaceQuestionAnswerService(
    IMarketplaceQuestionRepository questionRepository,
    IMarketplaceQuestionAiSettingRepository aiSettingRepository,
    IMarketplaceQuestionAiChannelSettingRepository aiChannelSettingRepository,
    IMarketplaceQuestionAiModelMappingRepository aiModelMappingRepository,
    IMarketplaceQuestionAiDraftRepository aiDraftRepository,
    IMarketplaceQuestionAiAttemptRepository aiAttemptRepository,
    IAiRequestLogRepository aiRequestLogRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    IUserRepository userRepository,
    IRoleUserService roleUserService,
    IMarketplaceQuestionService questionService,
    IMarketplaceQuestionSyncService syncService,
    IMarketplaceQuestionAiModelResolver modelResolver,
    IMarketplaceQuestionKnowledgeSourceService knowledgeService,
    IOpenAiClientService openAiClientService,
    IAiCreditService aiCreditService,
    IEnumerable<IMarketplaceQuestionAnswerSender> answerSenders,
    IEnumerable<IMarketplaceQuestionProductContextProvider> productContextProviders,
    IMarketplaceQuestionSiteProductReader siteProductReader,
    IMarketplaceQuestionSizeAdviceService sizeAdviceService,
    IMarketplaceQuestionPushNotifier pushNotifier,
    IEnumerable<IMarketplaceQuestionChangeListener> changeListeners,
    IConversationComplaintRecorder complaintRecorder,
    ILogger<MarketplaceQuestionAnswerService> logger) : IMarketplaceQuestionAnswerService
{
    // Trendyol en az 10 karakter ister; diğer sağlayıcılar için de anlamlı bir alt sınırdır.
    private const int MinAnswerLength = MarketplaceQuestionAiPromptBuilder.MinAnswerLength;
    private const int DefaultMaxAnswerLength = MarketplaceQuestionAiPromptBuilder.DefaultMaxAnswerLength;
    private const int ErrorMessageMaxLength = 2000;

    // dbo.MarketplaceQuestionStatuses.Code; sonraki senkron sağlayıcının durumuyla yeniden yazar.
    private const string AnsweredStatusCode = "ANSWERED";

    private const int CustomerHistoryLimit = 3;
    private const int TestQuestionMaxLength = 1000;
    private const int TestProductLimit = 300;
    private const int ApprovedAnswerLimit = 5;

    // Senkronun elle tarama sınırı (MarketplaceQuestionSyncService.MaxManualSyncDays); daha eski soruda varsayılan tarama.
    private const int ResyncMaxDays = 7;

    // AI Geçmişi: log, denemenin başlangıç - kayıt aralığına bu payla eşlenir (log yazımı çağrının bitişinden az sonra olabilir).
    private static readonly TimeSpan LogMatchTolerance = TimeSpan.FromSeconds(5);

    // Cevap süresinin dolmasına bu kadar kalan soru otomatik işe alınmaz; gönderim yetişmeyebilir.
    private static readonly TimeSpan AutoAnswerExpiryMargin = MarketplaceQuestionQueries.SendExpiryMargin;

    // Test cevaplarının bir istekte gönderilen en fazla sayısı; istek uzun sürmesin, kalan için ekran yeniden çağırır.
    private const int TestDraftSendBatchSize = 20;

    // Ürün bilgisi olmadan güvenilir cevaplanamayan konular.
    private static readonly HashSet<string> ProductDependentCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        MarketplaceQuestionAiCategories.SizeRecommendation,
        MarketplaceQuestionAiCategories.Measurement,
        MarketplaceQuestionAiCategories.Stock,
        MarketplaceQuestionAiCategories.ProductInfo
    };

    // Ürünün bütün renk / beden seçenekleri ve stok durumu bilinmeden cevaplanamayan konular.
    private static readonly HashSet<string> VariantDependentCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        MarketplaceQuestionAiCategories.SizeRecommendation,
        MarketplaceQuestionAiCategories.Stock
    };

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAiDraftResponse> CreateAiDraftAsync(MarketplaceQuestionAiDraftRequest request, Guid userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var question = await GetAccessibleQuestionAsync(request.QuestionId, userId, tracking: false, cancellationToken);
        await aiCreditService.EnsureCreditAsync(question.CompanyId, AppCodes.MarketplaceQuestions, cancellationToken);
        var setting = await GetSettingAsync(question.CompanyId, cancellationToken);
        var model = await modelResolver.ResolveAsync(question.CompanyId, question.CompanyExtensionId, cancellationToken);

        var generation = await GenerateDraftAsync(question, setting, model, request.Tone, request.Length, userId, AiRequestSources.MarketplaceQuestionDraft, cancellationToken);
        var attempt = BuildAttempt(question, userId, AiRequestSources.MarketplaceQuestionDraft, generation);
        await aiAttemptRepository.AddAsync(attempt);

        if (generation.Draft is not { } draft)
        {
            SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Failed, MarketplaceQuestionAiHoldReasons.AiFailed,
                $"AI cevabı alınamadı: {generation.Error}");
            await aiAttemptRepository.SaveChangesAsync();
            throw AppErrors.MarketplaceQuestionAiDraftFailed(generation.Error ?? "model boş cevap döndü.");
        }

        SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Draft, null, "Taslak kullanıcıya gösterildi.");
        await SaveManualDraftAsync(question, draft, cancellationToken);
        await aiAttemptRepository.SaveChangesAsync();
        return draft;
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionDetailResponse> SendAnswerAsync(SendMarketplaceQuestionAnswerRequest request, Guid userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text))
            throw AppErrors.MarketplaceQuestionInvalidRequest("Cevap metni zorunludur.");

        var question = await GetAccessibleQuestionAsync(request.QuestionId, userId, tracking: true, cancellationToken);
        var extension = question.CompanyExtension.Extension;

        if (question.Status?.IsOpen != true)
            throw AppErrors.MarketplaceQuestionNotAnswerable("soru cevap beklemiyor.");
        if (question.ExpireDate is { } expireDate && expireDate <= DateTime.UtcNow)
            throw AppErrors.MarketplaceQuestionNotAnswerable("cevaplama süresi doldu.");

        var sender = FindSender(extension.Code)
            ?? throw AppErrors.MarketplaceQuestionNotAnswerable($"{extension.Name} sorularına panelden cevap gönderilemiyor.");

        // Şirket isterse cevap sonu metni elle yazılan cevaba da eklenir; AI taslağında zaten varsa ikinci kez eklenmez.
        var setting = await GetSettingAsync(question.CompanyId, cancellationToken);
        if (setting is { AddFooterToManualAnswers: true })
            text = MarketplaceQuestionAiPromptBuilder.AppendAnswerFooter(text, MarketplaceQuestionAiPromptBuilder.NormalizeAnswerFooter(setting.AnswerFooter));

        if (text.Length < MinAnswerLength || text.Length > sender.MaxAnswerLength)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Cevap {MinAnswerLength}-{sender.MaxAnswerLength} karakter olmalıdır.");

        // Gönderilmemiş bir AI taslağı varsa cevap AI destekli sayılır. Otomatik gönderilmiş (sonra reddedilmiş) taslak
        // kullanıcının yazdığı cevaba kaynaklık etmez.
        var aiDraft = await aiDraftRepository.GetWhere(d => d.QuestionId == question.Id).FirstOrDefaultAsync(cancellationToken);
        var usesAiDraft = aiDraft is not null
            && aiDraft.Status != MarketplaceQuestionAiDraftStatuses.Sent
            && !string.IsNullOrWhiteSpace(aiDraft.AnswerText);
        var isUnchanged = usesAiDraft
            && MarketplaceQuestionAnswerSources.NormalizeText(text) == MarketplaceQuestionAnswerSources.NormalizeText(aiDraft!.AnswerText);
        var answerSource = usesAiDraft ? MarketplaceQuestionAnswerSources.AiAssisted : MarketplaceQuestionAnswerSources.Manual;

        try
        {
            await SendToMarketplaceAsync(question, sender, text, userId, answerSource, isUnchanged, cancellationToken);
        }
        catch (MarketplaceQuestionAlreadyAnsweredException ex)
        {
            // Soru pazaryerinde (ör. kendi panelinden) cevaplanmış, bizde senkronlanmamış: yeniden okunur ki ekran güncellensin.
            logger.LogInformation(ex, "Soru {QuestionId} pazaryerinde zaten cevaplanmış; yeniden senkronlanıyor.", question.Id);
            await ResyncQuestionAsync(question, extension.Code, cancellationToken);
            var isRefreshed = !await MarkAnsweredIfStillOpenAsync(question.Id, cancellationToken);
            throw AppErrors.MarketplaceQuestionAlreadyAnswered(isRefreshed);
        }
        catch (InvalidOperationException ex)
        {
            throw AppErrors.MarketplaceQuestionAnswerFailed(ex.Message);
        }

        // Taslak varsa soru panelden cevaplanmış sayılır; AI metni karşılaştırma için olduğu gibi kalır.
        if (aiDraft is not null && aiDraft.Status != MarketplaceQuestionAiDraftStatuses.Sent)
        {
            aiDraft.Status = MarketplaceQuestionAiDraftStatuses.Sent;
            aiDraft.IsAutoSent = false;
            aiDraft.SentDate = DateTime.UtcNow;
            aiDraft.UpdatedDate = DateTime.UtcNow;
        }

        if (usesAiDraft)
            await MarkLastAttemptSentAsync(question.Id, isUnchanged, cancellationToken);

        await questionRepository.SaveChangesAsync();
        NotifyChanged(question.Id);
        return await questionService.GetByIdAsync(question.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionTestAnswerResponse> TestAnswerAsync(TestMarketplaceQuestionAnswerRequest request, Guid userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var questionText = request.QuestionText?.Trim();
        if (string.IsNullOrEmpty(questionText))
            throw AppErrors.MarketplaceQuestionInvalidRequest("Soru metni zorunludur.");
        if (questionText.Length > TestQuestionMaxLength)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Soru en fazla {TestQuestionMaxLength} karakter olabilir.");

        var companyId = await GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw AppErrors.MarketplaceQuestionInvalidRequest("kullanıcının şirketi yok.");
        var channel = await companyExtensionRepository
            .GetWhere(ce => ce.Id == request.CompanyExtensionId && ce.CompanyId == companyId, tracking: false)
            .Include(ce => ce.Extension)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.MarketplaceQuestionInvalidRequest("pazaryeri bulunamadı.");

        await aiCreditService.EnsureCreditAsync(companyId, AppCodes.MarketplaceQuestions, cancellationToken);
        var setting = await GetSettingAsync(companyId, cancellationToken);
        // Başka model yalnız Sistem Yöneticisi seçer ve ayarı değiştirmez; seçilmediyse pazaryerine tanımlı model.
        var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
        if (request.AiProviderId is not null && !isSystemAdmin)
            throw AppErrors.SystemAdminRequired;
        var model = request.AiProviderId is { } testProviderId
            ? await modelResolver.ResolveExplicitAsync(testProviderId, request.AiModelId, cancellationToken)
            : await modelResolver.ResolveAsync(companyId, channel.Id, cancellationToken);
        var productCode = NullIfBlank(request.ProductCode);

        // Sohbetin önceki soruları gerçek akıştaki "müşterinin önceki soruları" yerine geçer.
        var history = (request.History ?? [])
            .Where(t => !string.IsNullOrWhiteSpace(t.Question))
            .TakeLast(CustomerHistoryLimit)
            .Select(t => new MarketplaceQuestionQaPair(t.Question.Trim(), NullIfBlank(t.Answer)))
            .ToList();

        var source = new DraftSource(
            companyId,
            channel.Extension.Code,
            channel.Extension.Name,
            productCode,
            NullIfBlank(request.Barcode),
            NullIfBlank(request.ProductName),
            questionText,
            DateTime.UtcNow,
            history,
            await GetApprovedAnswersAsync(companyId, productCode, excludeQuestionId: null, cancellationToken),
            "test",
            AiRequestSources.MarketplaceQuestionTest,
            QuestionId: null);

        var generation = await RunDraftAsync(source, setting, model, NullIfBlank(request.Tone), NullIfBlank(request.Length), userId, cancellationToken);
        var draft = generation.Draft;
        var (wouldAutoSend, autoSendNote) = draft is null
            ? (false, "AI cevabı alınamadı.")
            : await ExplainAutoSendAsync(channel, draft, cancellationToken);

        var log = isSystemAdmin
            ? new MarketplaceQuestionTestLog(
                generation.Instructions,
                generation.Message,
                generation.Result.Response,
                generation.Result.Model,
                model.ProviderName,
                generation.Result.InputTokens,
                generation.Result.OutputTokens,
                generation.Result.TotalTokens,
                generation.Result.CostUsd,
                generation.DurationMs,
                generation.Error)
            : null;

        return new MarketplaceQuestionTestAnswerResponse(
            draft?.AnswerText,
            draft?.Category,
            draft?.NeedsReview ?? true,
            draft?.ReviewReason,
            generation.ProductContext is not null || generation.SiteProductContext is not null,
            draft?.Model ?? generation.Result.Model,
            wouldAutoSend,
            autoSendNote,
            generation.ProductContext,
            generation.KnowledgeCount,
            generation.Error,
            log,
            generation.SizeAdvice,
            generation.SiteProductContext);
    }

    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionTestProductResponse>> GetTestProductsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetUserCompanyIdAsync(userId, cancellationToken);
        if (companyId is null)
            return [];

        var rows = await questionRepository
            .GetWhere(q => q.CompanyId == companyId && q.ProductCode != null && q.ProductCode != "", tracking: false)
            .GroupBy(q => new { q.CompanyExtensionId, q.ProductCode })
            .Select(g => new
            {
                g.Key.CompanyExtensionId,
                g.Key.ProductCode,
                ProductName = g.Max(q => q.ProductName),
                Barcode = g.Max(q => q.Barcode),
                Count = g.Count(),
                LastQuestionDate = g.Max(q => q.QuestionDate)
            })
            .OrderByDescending(x => x.LastQuestionDate)
            .Take(TestProductLimit)
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => new MarketplaceQuestionTestProductResponse(x.CompanyExtensionId, x.ProductCode!, x.ProductName, x.Barcode, x.Count, x.LastQuestionDate))
            .ToList();
    }

    // Test Alanı'nda cevabın neden gönderilmeyeceği (MarketplaceQuestionAutoSendPolicy.FindHold).
    private static readonly Dictionary<string, string> AutoSendHoldNotes = new(StringComparer.Ordinal)
    {
        [MarketplaceQuestionAiHoldReasons.NeedsReview] = "AI emin değil; cevap gönderilmez, taslakta onayınızı beklerdi.",
        [MarketplaceQuestionAiHoldReasons.EmptyAnswer] = "Cevap boş; taslakta onayınızı beklerdi.",
        [MarketplaceQuestionAiHoldReasons.CategoryNotAllowed] = "Bu konudaki cevaplar her zaman onay bekler; cevap taslakta beklerdi."
    };

    /// <summary>Otomatik cevaplamanın bu taslağı göndereceğini mi bekleteceğini, nedeniyle döner (AutoAnswerQuestionAsync ile aynı kural).</summary>
    private async Task<(bool WouldSend, string Note)> ExplainAutoSendAsync(CompanyExtension channel, MarketplaceQuestionAiDraftResponse draft, CancellationToken cancellationToken)
    {
        if (FindSender(channel.Extension.Code) is null)
            return (false, $"{channel.Extension.Name} sorularına panelden cevap gönderilemiyor; otomatik cevaplama bu pazaryerinde çalışmaz.");
        if (!await aiModelMappingRepository.GetWhere(m => m.ExtensionId == channel.ExtensionId, tracking: false).AnyAsync(cancellationToken))
            return (false, $"{channel.Extension.Name} için AI modeli tanımlı değil; otomatik cevaplama bu pazaryerinde çalışmaz.");

        var channelSetting = await aiChannelSettingRepository
            .GetWhere(c => c.CompanyExtensionId == channel.Id, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        if (channelSetting?.IsAutoAnswerEnabled != true)
            return (false, "Bu pazaryerinde otomatik cevaplama kapalı; cevap kontrol için bekletilirdi.");

        var policy = new MarketplaceQuestionAutoSendPolicy(channelSetting);
        if (policy.FindHold(draft) is { } hold)
            return (false, AutoSendHoldNotes.GetValueOrDefault(hold.Reason, "Cevap taslakta onayınızı beklerdi."));
        if (channelSetting.IsTestMode)
            return (false, "Otomatik cevaplama bu cevabı gönderecekti; ancak bu pazaryerinde test modu açık olduğu için pazaryerine gönderilmez, taslak olarak bekletilirdi.");
        return (true, policy.SkipsReview(draft)
            ? "AI emin değil; ancak bu konuda \"Otomatik gönder\" seçili olduğu için cevap müşteriye gönderilirdi."
            : "Otomatik cevaplamada bu cevap müşteriye gönderilirdi.");
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAutoAnswerResult> AutoAnswerCompanyAsync(Guid companyId, int maxQuestions, CancellationToken cancellationToken = default)
    {
        if (maxQuestions <= 0)
            return new MarketplaceQuestionAutoAnswerResult(0, 0, 0, 0);

        // Otomatik cevaplama pazaryeri bazındadır: yalnız açık ve modeli tanımlı pazaryerlerinin soruları, kendi konu listesiyle.
        var mappings = aiModelMappingRepository.GetAll(tracking: false);
        var channels = await aiChannelSettingRepository
            .GetWhere(c => c.CompanyId == companyId && c.IsAutoAnswerEnabled, tracking: false)
            .Where(c => mappings.Any(m => m.ExtensionId == c.CompanyExtension.ExtensionId))
            .ToListAsync(cancellationToken);
        if (channels.Count == 0)
            return new MarketplaceQuestionAutoAnswerResult(0, 0, 0, 0);

        var policies = channels.ToDictionary(c => c.CompanyExtensionId, c => new MarketplaceQuestionAutoSendPolicy(c));
        var testModeChannelIds = channels.Where(c => c.IsTestMode).Select(c => c.CompanyExtensionId).ToHashSet();
        var channelIds = policies.Keys.ToList();

        var setting = await GetSettingAsync(companyId, cancellationToken);
        var senderCodes = answerSenders.Select(s => s.ProviderCode).ToList();
        var minExpireDate = DateTime.UtcNow.Add(AutoAnswerExpiryMargin);
        // İç sorgu da izlenir okunur: iç içe sorgudaki AsNoTracking bütün sorguyu izlenmez yapar, gönderilen cevap ve sorunun
        // durumu kaydedilmez (soru açık kalır, ekranda cevap reddedilmiş görünür).
        var drafts = aiDraftRepository.GetAll();

        var questions = await questionRepository
            .GetWhere(q => q.CompanyId == companyId
                && channelIds.Contains(q.CompanyExtensionId)
                && q.Status != null && q.Status.IsOpen
                && (q.ExpireDate == null || q.ExpireDate > minExpireDate)
                && senderCodes.Contains(q.CompanyExtension.Extension.Code)
                && !drafts.Any(d => d.QuestionId == q.Id))
            .Include(q => q.Status)
            .Include(q => q.CompanyExtension).ThenInclude(ce => ce.Extension)
            .Include(q => q.Answers)
            .OrderBy(q => q.ExpireDate ?? DateTime.MaxValue)
            .ThenBy(q => q.QuestionDate)
            .Take(maxQuestions)
            .ToListAsync(cancellationToken);

        if (questions.Count == 0)
            return new MarketplaceQuestionAutoAnswerResult(0, 0, 0, 0);

        // Model pazaryeri başına bir kez çözülür; çözülemeyen pazaryerinin soruları taslaksız kalır, sonraki turda alınır.
        var models = new Dictionary<Guid, MarketplaceQuestionAiModelSelection?>();
        int sent = 0, pending = 0, failed = 0, testMode = 0;
        var heldQuestionIds = new List<Guid>();
        var answeredQuestionIds = new List<Guid>();
        foreach (var question in questions)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // AI kredisi bittiyse kalan sorular taslaksız kalır; kredi yüklenince sonraki turda cevaplanır
            if (!await aiCreditService.HasCreditAsync(companyId, AppCodes.MarketplaceQuestions, cancellationToken))
                break;

            if (!models.TryGetValue(question.CompanyExtensionId, out var model))
            {
                try
                {
                    model = await modelResolver.ResolveAsync(companyId, question.CompanyExtensionId, cancellationToken);
                }
                catch (AppException ex)
                {
                    logger.LogWarning("Soru otomatik cevaplama atlandı, model çözülemedi. CompanyId={CompanyId} CompanyExtensionId={CompanyExtensionId}: {Message}",
                        companyId, question.CompanyExtensionId, ex.Message);
                    model = null;
                }
                models[question.CompanyExtensionId] = model;
            }
            if (model is null)
                continue;

            var (entity, attempt) = await AutoAnswerQuestionAsync(question, setting, model, policies[question.CompanyExtensionId],
                testModeChannelIds.Contains(question.CompanyExtensionId), cancellationToken);
            switch (entity.Status)
            {
                case MarketplaceQuestionAiDraftStatuses.Sent: sent++; break;
                case MarketplaceQuestionAiDraftStatuses.PendingReview: pending++; break;
                default: failed++; break;
            }
            if (entity.IsTestMode)
                testMode++;

            try
            {
                await aiDraftRepository.AddAsync(entity);
                await aiAttemptRepository.AddAsync(attempt);
                await aiDraftRepository.SaveChangesAsync();
                NotifyChanged(question.Id);
            }
            catch (DbUpdateException ex)
            {
                // Genelde aynı anda ekrandan taslak üretilmiştir. Bağlam kirlendiği için bu şirketin turu burada biter;
                // gönderilen cevap kaydedilemediyse sonraki senkron pazaryerinden alır.
                logger.LogWarning(ex, "Soru otomatik cevap taslağı kaydedilemedi. QuestionId={QuestionId}", question.Id);
                break;
            }

            // Müşteriye giden cevap bildirilir (test modunda cevap gönderilmez, taslak Sent olmaz).
            if (entity.Status == MarketplaceQuestionAiDraftStatuses.Sent)
                answeredQuestionIds.Add(question.Id);

            // Kontrole kalan soru bildirilir: AI bekletti ya da cevap üretemedi. Test modu (cevap zaten gönderilmez) ve
            // gönderim hatası (soru çoğunlukla başka yerden cevaplanmıştır) bildirilmez.
            if (!testModeChannelIds.Contains(question.CompanyExtensionId)
                && (attempt.Outcome == MarketplaceQuestionAiAttemptOutcomes.Held
                    || (attempt.Outcome == MarketplaceQuestionAiAttemptOutcomes.Failed && attempt.OutcomeReason == MarketplaceQuestionAiHoldReasons.AiFailed)))
                heldQuestionIds.Add(question.Id);
        }

        // Bildirim kendi scope'unda hazırlanır; kayıt hatasıyla kirlenen bağlam onu etkilemez.
        if (answeredQuestionIds.Count > 0)
            await pushNotifier.NotifyAiAnsweredAsync(companyId, answeredQuestionIds, cancellationToken);
        if (heldQuestionIds.Count > 0)
            await pushNotifier.NotifyAiHeldAsync(companyId, heldQuestionIds, cancellationToken);

        return new MarketplaceQuestionAutoAnswerResult(sent + pending + failed, sent, pending, failed, testMode);
    }

    /// <summary>
    /// Tek soruya taslak üretir, uygunsa gönderir; sonucu kaydedilecek taslak satırı ve AI Geçmişi denemesi (kararın
    /// nedeniyle) olarak döner. <paramref name="isTestMode"/> ise gönderilecek cevap pazaryerine gitmez, test taslağı
    /// olarak kontrol bekler.
    /// </summary>
    private async Task<(MarketplaceQuestionAiDraft Draft, MarketplaceQuestionAiAttempt Attempt)> AutoAnswerQuestionAsync(
        MarketplaceQuestion question,
        MarketplaceQuestionAiSetting? setting,
        MarketplaceQuestionAiModelSelection model,
        MarketplaceQuestionAutoSendPolicy policy,
        bool isTestMode,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var entity = new MarketplaceQuestionAiDraft
        {
            Id = Guid.NewGuid(),
            QuestionId = question.Id,
            CompanyId = question.CompanyId,
            Category = MarketplaceQuestionAiCategories.Other,
            CreatedDate = now,
            UpdatedDate = now
        };

        DraftGeneration? generation = null;
        string? error = null;
        try
        {
            generation = await GenerateDraftAsync(question, setting, model, tone: null, length: null, userId: null, AiRequestSources.MarketplaceQuestionAutoAnswer, cancellationToken);
            error = generation.Error;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Soru için otomatik AI taslağı üretilemedi. QuestionId={QuestionId}", question.Id);
            error = ex.Message;
        }

        var attempt = BuildAttempt(question, userId: null, AiRequestSources.MarketplaceQuestionAutoAnswer, generation, startedDate: now);
        if (generation?.Draft is not { } draft)
        {
            entity.Status = MarketplaceQuestionAiDraftStatuses.Failed;
            entity.NeedsReview = true;
            entity.ErrorMessage = Truncate(error ?? "model boş cevap döndü.", ErrorMessageMaxLength);
            SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Failed, MarketplaceQuestionAiHoldReasons.AiFailed,
                $"AI cevabı alınamadı: {entity.ErrorMessage}");
            return (entity, attempt);
        }

        entity.AnswerText = draft.AnswerText;
        entity.Category = draft.Category;
        entity.NeedsReview = draft.NeedsReview;
        entity.ReviewReason = Truncate(draft.ReviewReason, 1000);
        entity.HasProductInfo = draft.HasProductInfo;
        entity.Model = draft.Model;

        // Bekletme nedeni raporda gruplanmak için kodla yazılır.
        if (policy.FindHold(draft) is { } held)
        {
            entity.Status = MarketplaceQuestionAiDraftStatuses.PendingReview;
            SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Held, held.Reason, held.Note);
            return (entity, attempt);
        }

        if (isTestMode)
        {
            // Cevap ve soru durumu değişmez; soru açık kalır, taslak ekranda soruyu açınca cevap alanına gelir.
            entity.Status = MarketplaceQuestionAiDraftStatuses.PendingReview;
            entity.IsTestMode = true;
            SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Held, MarketplaceQuestionAiHoldReasons.TestMode,
                "Test modu açık: otomatik cevaplama bu cevabı gönderecekti, pazaryerine gönderilmedi.");
            return (entity, attempt);
        }

        var sender = FindSender(question.CompanyExtension.Extension.Code)!;
        try
        {
            await SendToMarketplaceAsync(question, sender, draft.AnswerText.Trim(), userId: null,
                MarketplaceQuestionAnswerSources.AiAuto, isAiDraftUnchanged: true, cancellationToken);
            entity.Status = MarketplaceQuestionAiDraftStatuses.Sent;
            entity.IsAutoSent = true;
            entity.SentDate = DateTime.UtcNow;
            SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.AutoSent, null, policy.SkipsReview(draft)
                ? $"AI emin değildi ({draft.ReviewReason}); bu konuda \"Otomatik gönder\" seçili olduğu için cevap müşteriye gönderildi."
                : "Otomatik cevaplama cevabı müşteriye gönderdi.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Çoğunlukla soru bu arada başka yerden cevaplanmıştır; taslak ekranda kontrol için durur.
            logger.LogWarning(ex, "Otomatik cevap pazaryerine gönderilemedi. QuestionId={QuestionId}", question.Id);
            entity.Status = MarketplaceQuestionAiDraftStatuses.Failed;
            entity.ErrorMessage = Truncate(ex.Message, ErrorMessageMaxLength);
            SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Failed, MarketplaceQuestionAiHoldReasons.SendFailed,
                $"Pazaryerine gönderilemedi: {entity.ErrorMessage}");
        }

        return (entity, attempt);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionTestDraftSendResult> SendTestDraftsAsync(SendMarketplaceQuestionTestDraftsRequest request, Guid userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await GetUserCompanyIdAsync(userId, cancellationToken) ?? throw AppErrors.MarketplaceQuestionAccessDenied;
        var channel = await companyExtensionRepository
            .GetWhere(ce => ce.Id == request.CompanyExtensionId && ce.CompanyId == companyId, tracking: false)
            .Include(ce => ce.Extension)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.MarketplaceQuestionAccessDenied;
        var sender = FindSender(channel.Extension.Code)
            ?? throw AppErrors.MarketplaceQuestionNotAnswerable($"{channel.Extension.Name} sorularına panelden cevap gönderilemiyor.");

        // Taslaklar izlenir okunur: iç sorgudaki AsNoTracking soruları da izlenmez yapar, gönderilen cevap kaydedilmez.
        var pending = questionRepository
            .GetWhere(q => q.CompanyId == companyId && q.CompanyExtensionId == channel.Id)
            .WhereTestDraftPending(aiDraftRepository.GetAll(), DateTime.UtcNow);
        var questions = await pending
            .Include(q => q.Status)
            .Include(q => q.CompanyExtension).ThenInclude(ce => ce.Extension)
            .Include(q => q.Answers)
            .OrderByDeadline()
            .Take(TestDraftSendBatchSize)
            .ToListAsync(cancellationToken);

        var ids = questions.Select(q => q.Id).ToList();
        var drafts = await aiDraftRepository
            .GetWhere(d => ids.Contains(d.QuestionId))
            .ToDictionaryAsync(d => d.QuestionId, cancellationToken);
        // Taslağı bekleten deneme (held / test_mode) sonuca göre işaretlenir; neden raporda kalır.
        var attempts = (await aiAttemptRepository
                .GetWhere(a => ids.Contains(a.QuestionId)
                    && a.Outcome == MarketplaceQuestionAiAttemptOutcomes.Held
                    && a.OutcomeReason == MarketplaceQuestionAiHoldReasons.TestMode)
                .ToListAsync(cancellationToken))
            .GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.StartedDate).First());

        int sent = 0, failed = 0;
        foreach (var question in questions)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Arada (ör. AI ile Cevapla ile) değişmiş taslak atlanır.
            if (!drafts.TryGetValue(question.Id, out var draft)
                || !draft.IsTestMode || draft.Status != MarketplaceQuestionAiDraftStatuses.PendingReview)
                continue;

            var text = draft.AnswerText.Trim();
            string? error = null;
            if (text.Length < MinAnswerLength || text.Length > sender.MaxAnswerLength)
            {
                error = $"cevap {MinAnswerLength}-{sender.MaxAnswerLength} karakter olmalıdır.";
            }
            else
            {
                try
                {
                    await SendToMarketplaceAsync(question, sender, text, userId,
                        MarketplaceQuestionAnswerSources.AiAuto, isAiDraftUnchanged: true, cancellationToken);
                }
                catch (MarketplaceQuestionAlreadyAnsweredException)
                {
                    // Sonraki senkron soruyu pazaryerindeki cevabıyla günceller.
                    error = "soru pazaryerinde başka yerden cevaplanmış.";
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Test modundaki cevap pazaryerine gönderilemedi. QuestionId={QuestionId}", question.Id);
                    error = ex.Message;
                }
            }

            var now = DateTime.UtcNow;
            attempts.TryGetValue(question.Id, out var attempt);
            if (error is null)
            {
                draft.Status = MarketplaceQuestionAiDraftStatuses.Sent;
                draft.IsAutoSent = true;
                draft.SentDate = now;
                if (attempt is not null)
                {
                    attempt.IsSentUnchanged = true;
                    SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.AutoSent, attempt.OutcomeReason,
                        "Test modunda hazırlanan cevap, test modu kapatılırken kullanıcı onayıyla gönderildi.");
                }
                sent++;
            }
            else
            {
                draft.Status = MarketplaceQuestionAiDraftStatuses.Failed;
                draft.ErrorMessage = Truncate($"Test modundaki cevap gönderilemedi: {error}", ErrorMessageMaxLength);
                if (attempt is not null)
                    SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Failed, MarketplaceQuestionAiHoldReasons.SendFailed,
                        $"Test modunda hazırlanan cevap pazaryerine gönderilemedi: {error}");
                failed++;
            }
            draft.UpdatedDate = now;

            // Her soru ayrı kaydedilir: gönderilen cevap sonraki soru hata verse de kaybolmaz.
            await questionRepository.SaveChangesAsync();
            NotifyChanged(question.Id);
        }

        var remaining = await pending.CountAsync(cancellationToken);
        return new MarketplaceQuestionTestDraftSendResult(sent, failed, remaining);
    }

    /// <summary>
    /// Kayıtlı sorunun taslağını üretir: müşterinin önceki soruları ve ürüne verilmiş onaylı cevaplar veritabanından gelir.
    /// logSource AI logunda isteğin kaynağıdır (<see cref="AiRequestSources"/>: elle taslak / otomatik cevap).
    /// AI cevabı alınamazsa <see cref="DraftGeneration.Draft"/> boş, <see cref="DraftGeneration.Error"/> dolu döner
    /// (deneme AI Geçmişi'ne yazılabilsin diye hata fırlatılmaz).
    /// </summary>
    private async Task<DraftGeneration> GenerateDraftAsync(
        MarketplaceQuestion question,
        MarketplaceQuestionAiSetting? setting,
        MarketplaceQuestionAiModelSelection model,
        string? tone,
        string? length,
        Guid? userId,
        string logSource,
        CancellationToken cancellationToken)
    {
        var extension = question.CompanyExtension.Extension;
        var source = new DraftSource(
            question.CompanyId,
            extension.Code,
            extension.Name,
            question.ProductCode,
            question.Barcode,
            question.ProductName,
            question.QuestionText,
            question.QuestionDate,
            await GetCustomerHistoryAsync(question, cancellationToken),
            await GetApprovedAnswersAsync(question.CompanyId, question.ProductCode, question.Id, cancellationToken),
            question.Id.ToString(),
            logSource,
            question.Id);

        return await RunDraftAsync(source, setting, model, tone, length, userId, cancellationToken);
    }

    /// <summary>
    /// Taslağı üretir ve kontrol nedenlerini ekler (AI'ın istediği kontrol, ürün bilgisi eksikliği, kural dışı metin).
    /// Ton / uzunluk boşsa şirket ayarındaki varsayılan kullanılır.
    /// AI çağrısı başarısızsa <see cref="DraftGeneration.Draft"/> boştur; AI'a giden metin her durumda döner (Test Alanı logu).
    /// </summary>
    private async Task<DraftGeneration> RunDraftAsync(
        DraftSource source,
        MarketplaceQuestionAiSetting? setting,
        MarketplaceQuestionAiModelSelection model,
        string? tone,
        string? length,
        Guid? userId,
        CancellationToken cancellationToken)
    {
        var product = await TryGetProductContextAsync(source, cancellationToken);
        var productContext = product?.Text;
        var site = await TryGetSiteProductAsync(source, setting, product, cancellationToken);
        var sizeProduct = SizeAdviceProductOf(product, site);
        var sizeAdvice = sizeProduct is null
            ? null
            : await sizeAdviceService.AdviseAsync(
                source.CompanyId, sizeProduct, source.QuestionText, source.CustomerHistory.Select(h => h.Question), cancellationToken);
        var knowledge = await knowledgeService.GetActiveForPromptAsync(source.CompanyId, source.ProductCode, cancellationToken);

        var input = new MarketplaceQuestionAiPromptInput(
            source.ProviderName,
            source.QuestionDate,
            source.ProductName,
            source.QuestionText,
            productContext,
            source.CustomerHistory,
            source.ApprovedAnswers,
            knowledge,
            sizeAdvice,
            site?.Text);

        var maxLength = FindSender(source.ProviderCode)?.MaxAnswerLength ?? DefaultMaxAnswerLength;
        // Şirketin cevap sonu metni AI'a yazdırılmaz, cevaba sonradan eklenir; AI'ın sınırından onun yeri düşülür.
        var footer = MarketplaceQuestionAiPromptBuilder.NormalizeAnswerFooter(setting?.AnswerFooter);
        var style = MarketplaceQuestionAiPromptBuilder.ResolveStyle(tone, length, setting?.DefaultTone, setting?.DefaultLength);
        var instructionSections = await knowledgeService.GetActiveInstructionsAsync(source.CompanyId, cancellationToken);
        var policies = await knowledgeService.GetActivePoliciesAsync(cancellationToken);
        var complaintTypes = await GetComplaintTypesAsync(source.CompanyId, setting, cancellationToken);
        var instructions = MarketplaceQuestionAiPromptBuilder.BuildInstructions(
            style.Tone, style.Length, instructionSections, MarketplaceQuestionAiPromptBuilder.AiMaxAnswerLength(maxLength, footer), policies, footer,
            complaintTypes);
        var message = MarketplaceQuestionAiPromptBuilder.BuildQuestionMessage(input);
        var startedDate = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        var result = await openAiClientService.SendChatCompletionAsync(
            instructions,
            [new OpenAiInputItem { Role = "user", Content = message }],
            tools: null,
            logContext: new AiRequestLogContext(source.CompanyId, userId, AssistantId: model.AssistantId, Provider: model.ProviderName,
                Source: source.LogSource, SourceRecordId: source.QuestionId),
            modelCandidates: model.ModelCodes,
            aiProviderId: model.ProviderId,
            cancellationToken: cancellationToken);
        stopwatch.Stop();

        var generation = new DraftGeneration(null, instructions, message, result, productContext, knowledge.Count, stopwatch.ElapsedMilliseconds, null)
        {
            SiteProductContext = site?.Text,
            StartedDate = startedDate,
            Tone = style.Tone,
            Length = style.Length,
            CustomerHistoryCount = source.CustomerHistory.Count,
            ApprovedAnswerCount = source.ApprovedAnswers.Count,
            SizeAdvice = sizeAdvice
        };
        if (!result.Success || string.IsNullOrWhiteSpace(result.Response))
            return generation with { Error = result.Error ?? "model boş cevap döndü." };

        var draft = MarketplaceQuestionAiPromptBuilder.ParseDraft(result.Response);
        var answer = MarketplaceQuestionAiPromptBuilder.AppendAnswerFooter(draft.Answer, footer);
        // Test Alanı'ndaki soru (QuestionId boş) kaydedilmez.
        if (complaintTypes is not null && source.QuestionId is { } questionId && draft.Complaint is { } complaint)
            await RecordComplaintAsync(source.CompanyId, questionId, complaint, cancellationToken);

        var reasons = new List<string>();
        if (draft.NeedsReview)
            reasons.Add(draft.ReviewReason ?? "AI cevabın kontrol edilmesini istedi.");
        if (sizeAdvice is not null && draft.Category == MarketplaceQuestionAiCategories.SizeRecommendation
            && MarketplaceQuestionSizeAdviceService.FindReviewReason(sizeAdvice, draft.Answer) is { } sizeReason)
            reasons.Add(sizeReason);

        // Bilgiye dayanmayan ya da pazaryerinin reddedeceği cevap, konuda "Otomatik gönder" seçili olsa da onay bekler.
        var mandatoryReasons = new List<string>();
        if (product is null && site is null && ProductDependentCategories.Contains(draft.Category))
            mandatoryReasons.Add("Ürün bilgisi pazaryerinden alınamadı; ölçü / stok bilgisini kontrol edin.");
        // Sitedeki stok ve bedenler pazaryerindekiyle aynı olmayabilir.
        else if (product is null && VariantDependentCategories.Contains(draft.Category))
            mandatoryReasons.Add("Ürün bilgisi pazaryerinden alınamadı, sitenizden okundu; pazaryerindeki stok / beden durumunu kontrol edin.");
        else if (product is { IsVariantInfoComplete: false } && VariantDependentCategories.Contains(draft.Category))
            mandatoryReasons.Add("Ürünün bütün beden / renkleri ya da stok durumu pazaryerinden alınamadı; stok / beden bilgisini kontrol edin.");
        if (MarketplaceQuestionAiPromptBuilder.FindRuleViolation(answer, MinAnswerLength, maxLength) is { } violation)
            mandatoryReasons.Add(violation);
        if (knowledge.Count == 0)
            mandatoryReasons.Add("Aktif bilgi kaynağı yok; kargo / iade bilgisini kontrol edin.");
        reasons.AddRange(mandatoryReasons);

        return generation with
        {
            Reasoning = DescribeReasoning(sizeAdvice, draft.Reasoning),
            Draft = new MarketplaceQuestionAiDraftResponse(
                answer,
                draft.Category,
                reasons.Count > 0,
                reasons.Count > 0 ? string.Join(" ", reasons.Distinct()) : null,
                product is not null || site is not null,
                result.Model,
                sizeAdvice,
                mandatoryReasons.Count > 0)
        };
    }

    /// <summary>
    /// Şirket şikâyet kaydını açık tuttuysa (ayar satırı yoksa da açık) aktif şikâyet tiplerinin adları, tip yoksa boş liste;
    /// kapalıysa null (AI'dan şikâyet istenmez). Tipler okunamazsa şikâyet tipsiz istenir, cevap bozulmaz.
    /// </summary>
    private async Task<IReadOnlyList<string>?> GetComplaintTypesAsync(Guid companyId, MarketplaceQuestionAiSetting? setting, CancellationToken cancellationToken)
    {
        if (setting is { IsComplaintRecordEnabled: false })
            return null;

        try
        {
            return await complaintRecorder.GetActiveTypeNamesAsync(companyId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Şikâyet tipleri okunamadı. Company={CompanyId}", companyId);
            return [];
        }
    }

    /// <summary>
    /// Soruda görülen şikâyet Müşteri Şikâyetleri'ne yazılır (konuşma = soru). Aynı soruda yeniden taslak üretilirse AI'ın kaydı
    /// güncellenir, çoğalmaz. Kaydedilemezse taslak yine döner.
    /// </summary>
    private async Task RecordComplaintAsync(Guid companyId, Guid questionId, MarketplaceQuestionAiComplaint complaint, CancellationToken cancellationToken)
    {
        try
        {
            await complaintRecorder.RecordAsync(
                new ConversationComplaintRecord(companyId, questionId, complaint.TypeName, complaint.Description), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Soru şikâyeti kaydedilemedi. QuestionId={QuestionId}", questionId);
        }
    }

    /// <summary>AI Geçmişi'ndeki gerekçe; beden hesabı yapıldıysa sonucu başa yazılır (kalıcı kaydı budur).</summary>
    private static string? DescribeReasoning(MarketplaceQuestionSizeAdvice? advice, string? reasoning)
    {
        if (advice is null)
            return reasoning;

        var size = advice.Size is null
            ? "uygun beden yok"
            : $"{advice.Size} (güven {MarketplaceQuestionSizeAdviceService.ConfidenceText(advice.Confidence)})";
        return $"Beden hesabı: {advice.CustomerText} için {size}. {reasoning}".TrimEnd();
    }

    /// <summary>
    /// Ekrandan üretilen taslağı sorunun son taslağı olarak yazar. Gönderilmiş taslağın üzerine, soru yeniden cevap
    /// beklemiyorsa yazılmaz (otomatik gönderim bilgisi kaybolmasın).
    /// </summary>
    private async Task SaveManualDraftAsync(MarketplaceQuestion question, MarketplaceQuestionAiDraftResponse draft, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var entity = await aiDraftRepository.GetWhere(d => d.QuestionId == question.Id).FirstOrDefaultAsync(cancellationToken);
        if (entity is null)
        {
            entity = new MarketplaceQuestionAiDraft { Id = Guid.NewGuid(), QuestionId = question.Id, CompanyId = question.CompanyId, CreatedDate = now };
            await aiDraftRepository.AddAsync(entity);
        }
        else if (entity.Status == MarketplaceQuestionAiDraftStatuses.Sent && question.Status?.IsOpen != true)
        {
            return;
        }
        else
        {
            entity.CreatedDate = now;
        }

        entity.Status = MarketplaceQuestionAiDraftStatuses.PendingReview;
        entity.AnswerText = draft.AnswerText;
        entity.Category = draft.Category;
        entity.NeedsReview = draft.NeedsReview;
        entity.ReviewReason = Truncate(draft.ReviewReason, 1000);
        entity.HasProductInfo = draft.HasProductInfo;
        entity.Model = draft.Model;
        entity.IsAutoSent = false;
        entity.IsTestMode = false;
        entity.SentDate = null;
        entity.ErrorMessage = null;
        entity.UpdatedDate = now;
        await aiDraftRepository.SaveChangesAsync();
    }

    /// <summary>
    /// Cevabı pazaryerine gönderir; başarılıysa cevabı kaynağıyla soruya ekler ve soruyu cevaplandı yapar (kaydetmez).
    /// Otomatik cevapta <paramref name="userId"/> boştur. Sağlayıcı reddederse <see cref="InvalidOperationException"/>.
    /// </summary>
    private static async Task SendToMarketplaceAsync(
        MarketplaceQuestion question, IMarketplaceQuestionAnswerSender sender, string text, Guid? userId,
        string source, bool isAiDraftUnchanged, CancellationToken cancellationToken)
    {
        var externalAnswerId = await sender.SendAsync(question.CompanyId, question.ExternalQuestionId, text, cancellationToken);

        var now = DateTime.UtcNow;
        question.Answers.Add(new MarketplaceQuestionAnswer
        {
            Id = Guid.NewGuid(),
            QuestionId = question.Id,
            ExternalAnswerId = externalAnswerId,
            AnswerText = text,
            AnswerDate = now,
            AnsweredByUserId = userId,
            Source = source,
            IsAiDraftUnchanged = isAiDraftUnchanged,
            CreatedDate = now,
            UpdatedDate = now
        });
        question.StatusCode = AnsweredStatusCode;
        question.UpdatedDate = now;
    }

    // ══════════════════════════════════════════════════════════════
    // AI Geçmişi
    // ══════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAiHistoryResponse> GetAiHistoryAsync(Guid questionId, Guid userId, CancellationToken cancellationToken = default)
    {
        var question = await GetAccessibleQuestionAsync(questionId, userId, tracking: false, cancellationToken);
        var canViewRaw = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

        var attempts = await aiAttemptRepository
            .GetWhere(a => a.QuestionId == question.Id, tracking: false)
            .OrderBy(a => a.StartedDate)
            .ToListAsync(cancellationToken);

        var userIds = attempts.Where(a => a.UserId != null).Select(a => a.UserId!.Value).Distinct().ToList();
        var userNames = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await userRepository
                .GetWhere(u => userIds.Contains(u.Id), tracking: false)
                .ToDictionaryAsync(u => u.Id, u => $"{u.Name} {u.LastName}".Trim(), cancellationToken);

        // Ham metin yalnız Sistem Yöneticisi'ne: talimat bölümleri ve müşteri / ürün verisi içerir.
        var logs = canViewRaw && attempts.Count > 0
            ? await aiRequestLogRepository
                .GetWhere(l => l.SourceRecordId == question.Id && l.CompanyId == question.CompanyId, tracking: false)
                .OrderBy(l => l.CreatedDate)
                .Select(l => new MarketplaceQuestionAiAttemptLog(
                    l.Id, l.CreatedDate, l.Model, l.IsSuccess, l.ErrorMessage, l.RequestBody, l.ResponseBody,
                    l.TotalTokens, l.CostUsd, l.DurationMs))
                .ToListAsync(cancellationToken)
            : [];

        var items = attempts
            .Select(a => new MarketplaceQuestionAiAttemptResponse(
                a.Id, a.StartedDate, a.CreatedDate, a.RequestSource,
                a.UserId is { } uid ? userNames.GetValueOrDefault(uid) : null,
                a.Model, a.Tone, a.Length,
                a.HasProductInfo, a.KnowledgeCount, a.CustomerHistoryCount, a.ApprovedAnswerCount,
                a.AnswerText, a.Category, a.NeedsReview, a.ReviewReason, a.Reasoning,
                a.Outcome, a.OutcomeReason, a.OutcomeNote, a.OutcomeDate, a.IsSentUnchanged,
                a.ErrorMessage, a.DurationMs, a.TotalTokens, canViewRaw ? a.CostUsd : null,
                canViewRaw
                    ? logs.Where(l => l.CreatedDate >= a.StartedDate.Add(-LogMatchTolerance)
                            && l.CreatedDate <= a.CreatedDate.Add(LogMatchTolerance)).ToList()
                    : null))
            .ToList();

        return new MarketplaceQuestionAiHistoryResponse(canViewRaw, items);
    }

    /// <summary>AI Geçmişi satırı: AI'ın gördükleri ve cevabı; sonuç <see cref="SetOutcome"/> ile yazılır.</summary>
    private static MarketplaceQuestionAiAttempt BuildAttempt(
        MarketplaceQuestion question, Guid? userId, string requestSource, DraftGeneration? generation, DateTime? startedDate = null)
    {
        var now = DateTime.UtcNow;
        var draft = generation?.Draft;
        return new MarketplaceQuestionAiAttempt
        {
            Id = Guid.NewGuid(),
            QuestionId = question.Id,
            CompanyId = question.CompanyId,
            UserId = userId,
            RequestSource = requestSource,
            StartedDate = generation?.StartedDate is { } started && started != default ? started : startedDate ?? now,
            Model = Truncate(draft?.Model ?? generation?.Result.Model, 200),
            Tone = generation?.Tone,
            Length = generation?.Length,
            HasProductInfo = generation?.ProductContext is not null || generation?.SiteProductContext is not null,
            KnowledgeCount = generation?.KnowledgeCount ?? 0,
            CustomerHistoryCount = generation?.CustomerHistoryCount ?? 0,
            ApprovedAnswerCount = generation?.ApprovedAnswerCount ?? 0,
            AnswerText = draft?.AnswerText,
            Category = draft?.Category,
            NeedsReview = draft?.NeedsReview ?? true,
            ReviewReason = Truncate(draft?.ReviewReason, 1000),
            Reasoning = Truncate(generation?.Reasoning, 1000),
            ErrorMessage = Truncate(generation?.Error, ErrorMessageMaxLength),
            DurationMs = generation?.DurationMs,
            TotalTokens = generation?.Result.TotalTokens,
            CostUsd = generation?.Result.CostUsd,
            CreatedDate = now,
            UpdatedDate = now
        };
    }

    private static void SetOutcome(MarketplaceQuestionAiAttempt attempt, string outcome, string? reason, string? note)
    {
        attempt.Outcome = outcome;
        attempt.OutcomeReason = reason;
        attempt.OutcomeNote = Truncate(note, 1000);
        attempt.OutcomeDate = DateTime.UtcNow;
        attempt.UpdatedDate = DateTime.UtcNow;
    }

    /// <summary>
    /// Kullanıcı taslaktan sonra cevabı gönderdi: taslağı üreten son deneme (ekranda gösterilen ya da otomatik cevaplamanın
    /// beklettiği) gönderildi olarak işaretlenir. Bekletme nedeni raporda kalır (kaydetmez).
    /// </summary>
    private async Task MarkLastAttemptSentAsync(Guid questionId, bool isUnchanged, CancellationToken cancellationToken)
    {
        var attempt = await aiAttemptRepository
            .GetWhere(a => a.QuestionId == questionId
                && (a.Outcome == MarketplaceQuestionAiAttemptOutcomes.Draft || a.Outcome == MarketplaceQuestionAiAttemptOutcomes.Held))
            .OrderByDescending(a => a.StartedDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (attempt is null)
            return;

        var how = isUnchanged ? "değiştirmeden" : "değiştirerek";
        var note = attempt.Outcome == MarketplaceQuestionAiAttemptOutcomes.Held
            ? $"{attempt.OutcomeNote} Sonra kullanıcı taslağı {how} gönderdi."
            : $"Kullanıcı taslağı {how} gönderdi.";
        attempt.IsSentUnchanged = isUnchanged;
        SetOutcome(attempt, MarketplaceQuestionAiAttemptOutcomes.Sent, attempt.OutcomeReason, note);
    }

    /// <summary>
    /// Sorunun pazaryerini, soru tarihinden bu yana yeniden tarar (en fazla senkronun izin verdiği 7 gün); hata
    /// kullanıcının işlemini bozmaz, yalnız loglanır. Tarama kendi scope'unda yazar; bu istekteki soru nesnesi kaydedilmez.
    /// </summary>
    private async Task ResyncQuestionAsync(MarketplaceQuestion question, string providerCode, CancellationToken cancellationToken)
    {
        try
        {
            var now = DateTime.UtcNow;
            var start = question.QuestionDate.AddMinutes(-5);
            var startDate = now - start <= TimeSpan.FromDays(ResyncMaxDays) ? start : (DateTime?)null;
            await syncService.SyncCompanyAsync(
                new MarketplaceQuestionSyncRequest(question.CompanyId, providerCode, startDate, startDate is null ? null : now),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Soru {QuestionId} yeniden senkronlanamadı.", question.Id);
        }
    }

    /// <summary>
    /// Pazaryerinin "zaten cevaplanmış" dediği soru yeniden taramadan sonra da açıksa (tarama hata verdi ya da pazaryeri
    /// listede durumu henüz değiştirmedi) cevaplandı yapılır; açık listede kalıp yeniden cevaplanmaya çalışılmasın.
    /// Cevap metni pazaryerinden okunduğunda senkronla gelir. Soru burada kapatıldıysa true döner.
    /// </summary>
    private async Task<bool> MarkAnsweredIfStillOpenAsync(Guid questionId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var affected = await questionRepository
            .GetWhere(q => q.Id == questionId && q.Status != null && q.Status.IsOpen, tracking: false)
            .ExecuteUpdateAsync(set => set
                .SetProperty(q => q.StatusCode, AnsweredStatusCode)
                .SetProperty(q => q.UpdatedDate, now), cancellationToken);
        if (affected == 0)
            return false;

        logger.LogWarning("Soru {QuestionId} yeniden taramada güncellenmedi; pazaryerinin yanıtına göre cevaplandı yapıldı.", questionId);
        NotifyChanged(questionId);
        return true;
    }

    /// <summary>Cevaplanan soruyu, değişikliği izleyen uygulamalara (ör. Mesaj Merkezi) bildirir; beklemez.</summary>
    private void NotifyChanged(Guid questionId)
    {
        foreach (var listener in changeListeners)
            listener.OnQuestionsChanged([questionId]);
    }

    /// <summary>Soru kullanıcının kendi şirketine ait değilse 403 fırlatır.</summary>
    private async Task<MarketplaceQuestion> GetAccessibleQuestionAsync(Guid questionId, Guid userId, bool tracking, CancellationToken cancellationToken)
    {
        if (questionId == Guid.Empty)
            throw AppErrors.MarketplaceQuestionInvalidRequest("QuestionId zorunludur.");

        var question = await questionRepository
            .GetWhere(q => q.Id == questionId, tracking)
            .Include(q => q.Status)
            .Include(q => q.CompanyExtension).ThenInclude(ce => ce.Extension)
            .Include(q => q.Answers)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.MarketplaceQuestionNotFound;

        var userCompanyId = await GetUserCompanyIdAsync(userId, cancellationToken);
        if (userCompanyId != question.CompanyId)
            throw AppErrors.MarketplaceQuestionAccessDenied;

        return question;
    }

    private Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken) =>
        userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

    private Task<MarketplaceQuestionAiSetting?> GetSettingAsync(Guid companyId, CancellationToken cancellationToken) =>
        aiSettingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Ürün bilgisi alınamazsa taslak yine üretilir; AI bilginin olmadığını bilir ve gözden geçirme ister.</summary>
    private async Task<MarketplaceQuestionProductContext?> TryGetProductContextAsync(DraftSource source, CancellationToken cancellationToken)
    {
        var provider = productContextProviders.FirstOrDefault(p => string.Equals(p.ProviderCode, source.ProviderCode, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
            return null;

        try
        {
            return await provider.GetProductContextAsync(source.CompanyId, source.ProductCode, source.Barcode, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Soru için ürün bilgisi alınamadı. Question={Question}, Provider={Provider}", source.LogKey, source.ProviderCode);
            return null;
        }
    }

    /// <summary>
    /// Ürün Bilgisi ayarındaki siteden aynı ürün: "missing" ayarında yalnız ürün pazaryerinden okunamadıysa, "always" ayarında her
    /// soruda okunur. Ürün önce barkodlarla (soru + pazaryerindeki seçenekler), sonra ürün koduyla aranır. Site okunamazsa taslak
    /// site bilgisi olmadan üretilir.
    /// </summary>
    private async Task<MarketplaceQuestionSiteProduct?> TryGetSiteProductAsync(
        DraftSource source, MarketplaceQuestionAiSetting? setting, MarketplaceQuestionProductContext? product, CancellationToken cancellationToken)
    {
        if (setting?.SiteCompanyExtensionId is not { } siteId)
            return null;
        if (product is not null && setting.SiteLookupMode != MarketplaceQuestionSiteLookupModes.Always)
            return null;

        var barcodes = new[] { source.Barcode }
            .Concat(product?.Barcodes ?? [])
            .Select(b => b?.Trim())
            .Where(b => !string.IsNullOrEmpty(b))
            .Select(b => b!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var productCode = NullIfBlank(source.ProductCode);
        if (barcodes.Count == 0 && productCode is null)
            return null;

        try
        {
            return await siteProductReader.FindProductAsync(
                source.CompanyId, siteId, new MarketplaceQuestionSiteProductQuery(barcodes, productCode), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Soru için ürün siteden okunamadı. Question={Question}, Site={Site}", source.LogKey, siteId);
            return null;
        }
    }

    /// <summary>
    /// Beden hesabının ürünü: pazaryerindeki ürün (bedenler ve stok pazaryerinden); sitedeki açıklama ölçü tablosunu taşıyabileceği için
    /// sonuna eklenir. Ürün pazaryerinden okunamadıysa sitedeki ürün.
    /// </summary>
    private static MarketplaceQuestionProductContext? SizeAdviceProductOf(MarketplaceQuestionProductContext? product, MarketplaceQuestionSiteProduct? site)
    {
        if (site is null)
            return product;
        if (product is null)
            return new MarketplaceQuestionProductContext(site.Text, site.SizeProduct, Gender: null);

        var siteDescription = site.SizeProduct.Description;
        if (string.IsNullOrWhiteSpace(siteDescription))
            return product;

        var description = string.IsNullOrWhiteSpace(product.SizeProduct.Description)
            ? siteDescription
            : product.SizeProduct.Description + "\n" + siteDescription;
        return product with { SizeProduct = product.SizeProduct with { Description = description } };
    }

    /// <summary>Aynı müşterinin aynı üründe daha önce sorduğu sorular; "M beden mi yani" gibi devam sorularını anlamak için.</summary>
    private async Task<IReadOnlyList<MarketplaceQuestionQaPair>> GetCustomerHistoryAsync(MarketplaceQuestion question, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(question.ExternalCustomerId) || string.IsNullOrWhiteSpace(question.ProductCode))
            return [];

        var history = await questionRepository
            .GetWhere(q => q.CompanyExtensionId == question.CompanyExtensionId
                && q.ExternalCustomerId == question.ExternalCustomerId
                && q.ProductCode == question.ProductCode
                && q.Id != question.Id
                && q.QuestionDate <= question.QuestionDate, tracking: false)
            .OrderByDescending(q => q.QuestionDate)
            .Take(CustomerHistoryLimit)
            .Select(q => new MarketplaceQuestionQaPair(
                q.QuestionText,
                q.Answers.Where(a => !a.IsRejected).OrderByDescending(a => a.AnswerDate).Select(a => a.AnswerText).FirstOrDefault()))
            .ToListAsync(cancellationToken);

        history.Reverse();
        return history;
    }

    /// <summary>
    /// Aynı ürüne panelden (kullanıcı onayıyla) verilmiş cevaplar. Pazaryerinden gelen ve otomatik gönderilen cevaplar
    /// alınmaz (ikisinde de cevaplayan kullanıcı boştur): kalıp metinler ve AI'ın kendi cevapları AI'ı aynı kalıba iter.
    /// </summary>
    private async Task<IReadOnlyList<MarketplaceQuestionQaPair>> GetApprovedAnswersAsync(
        Guid companyId, string? productCode, Guid? excludeQuestionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(productCode))
            return [];

        return await questionRepository
            .GetWhere(q => q.CompanyId == companyId && q.ProductCode == productCode && q.Id != excludeQuestionId, tracking: false)
            .SelectMany(q => q.Answers
                .Where(a => a.AnsweredByUserId != null && !a.IsRejected)
                .Select(a => new { q.QuestionText, a.AnswerText, a.AnswerDate }))
            .OrderByDescending(x => x.AnswerDate)
            .Take(ApprovedAnswerLimit)
            .Select(x => new MarketplaceQuestionQaPair(x.QuestionText, x.AnswerText))
            .ToListAsync(cancellationToken);
    }

    private IMarketplaceQuestionAnswerSender? FindSender(string providerCode) =>
        answerSenders.FirstOrDefault(s => string.Equals(s.ProviderCode, providerCode, StringComparison.OrdinalIgnoreCase));

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Taslağın girdisi: kayıtlı sorudan ya da Test Alanı'ndan. LogKey uyarı loglarında sorunun kimliğidir (soru Id'si ya da
    /// "test"); LogSource / QuestionId AI logunun (AiRequestLogs) kaynağı ve kaydıdır (Test Alanı'nda soru yoktur).
    /// </summary>
    private sealed record DraftSource(
        Guid CompanyId,
        string ProviderCode,
        string ProviderName,
        string? ProductCode,
        string? Barcode,
        string? ProductName,
        string QuestionText,
        DateTime QuestionDate,
        IReadOnlyList<MarketplaceQuestionQaPair> CustomerHistory,
        IReadOnlyList<MarketplaceQuestionQaPair> ApprovedAnswers,
        string LogKey,
        string LogSource,
        Guid? QuestionId);

    /// <summary>AI çağrısının girdisi, ham sonucu ve (başarılıysa) çözümlenmiş taslak.</summary>
    private sealed record DraftGeneration(
        MarketplaceQuestionAiDraftResponse? Draft,
        string Instructions,
        string Message,
        OpenAiCallResult Result,
        string? ProductContext,
        int KnowledgeCount,
        long DurationMs,
        string? Error)
    {
        /// <summary>AI'a verilen sitedeki ürün bilgisi (Ürün Bilgisi ayarı); site okunmadıysa ya da ürün sitede yoksa boş.</summary>
        public string? SiteProductContext { get; init; }

        /// <summary>AI çağrısının başladığı an; AI Geçmişi'nde log eşlemesinin alt sınırı.</summary>
        public DateTime StartedDate { get; init; }

        public string? Tone { get; init; }
        public string? Length { get; init; }
        public int CustomerHistoryCount { get; init; }
        public int ApprovedAnswerCount { get; init; }

        /// <summary>Soruda ölçü yazıyorsa beden hesabı.</summary>
        public MarketplaceQuestionSizeAdvice? SizeAdvice { get; init; }

        /// <summary>Modelin kısa gerekçesi; beden hesabı yapıldıysa başında sonucu.</summary>
        public string? Reasoning { get; init; }
    }
}
