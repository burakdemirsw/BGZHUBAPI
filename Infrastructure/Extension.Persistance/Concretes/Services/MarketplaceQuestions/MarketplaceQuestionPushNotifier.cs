#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Services;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nin telefon bildirimleri. Az soru tek tek (dokununca o pazaryerinin soruları açılır), çok soru
/// tek bildirimde toplu gider; aynı sorunun sonraki bildirimi telefonda öncekinin yerine geçer (etiket: soru). Her
/// bildirim kendi scope'unda hazırlanır, hata yalnız loglanır.
/// </summary>
public sealed class MarketplaceQuestionPushNotifier(
    IServiceScopeFactory scopeFactory,
    ILogger<MarketplaceQuestionPushNotifier> logger) : IMarketplaceQuestionPushNotifier
{
    /// <summary>Bu sayıya kadar soru tek tek bildirilir; fazlası tek bildirimde toplanır.</summary>
    private const int MaxSingleNotifications = 3;

    /// <summary>Senkronda gelen ama bundan eski soru (ilk tarama, geç gelen kayıt) yeni sayılmaz.</summary>
    private static readonly TimeSpan NewQuestionMaxAge = TimeSpan.FromHours(24);

    private const int DefaultDeadlineHours = 3;

    /// <summary>"AI cevapladı" bildiriminde soru bu kadar karaktere kısalır; bildirim metninin (200) kalanı cevaba kalır.</summary>
    private const int AnsweredQuestionMaxLength = 80;

    private const string ListUrl = MarketplaceQuestionPushTypes.MenuUrl;

    /// <inheritdoc />
    public async Task NotifyNewQuestionsAsync(Guid companyId, Guid companyExtensionId, IReadOnlyCollection<Guid> questionIds, CancellationToken cancellationToken = default)
    {
        if (questionIds.Count == 0)
            return;

        try
        {
            using var scope = scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IPushNotificationPublisher>();
            var state = await publisher.GetTypeStateAsync(companyId, MarketplaceQuestionPushTypes.NewQuestion, cancellationToken);
            if (!state.IsEnabled)
                return;

            // Ayar açıksa (varsayılan) otomatik cevaplanan pazaryerinin sorusu bildirilmez; AI bekletirse ayrı bildirim gider.
            if (state.ParameterValue != 0 && await IsAutoAnsweredAsync(scope.ServiceProvider, companyExtensionId, cancellationToken))
                return;

            var minQuestionDate = DateTime.UtcNow.Subtract(NewQuestionMaxAge);
            var questions = await LoadQuestionsAsync(scope.ServiceProvider, companyId, questionIds,
                q => q.QuestionDate >= minQuestionDate, cancellationToken);
            if (questions.Count == 0)
                return;

            if (questions.Count <= MaxSingleNotifications)
            {
                foreach (var question in questions)
                {
                    await publisher.PublishAsync(new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.NewQuestion,
                        $"Yeni soru · {question.PlatformName}", Summary(question), PlatformUrl(question.PlatformCode),
                        QuestionTag(question.Id), [question.Id.ToString()]), cancellationToken);
                }
                return;
            }

            var first = questions[0];
            await publisher.PublishAsync(new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.NewQuestion,
                $"{questions.Count} yeni soru · {first.PlatformName}",
                $"{Summary(first)} ve {questions.Count - 1} soru daha",
                PlatformUrl(first.PlatformCode), $"mq-new-{companyExtensionId:N}",
                questions.Select(q => q.Id.ToString()).ToList()), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Yeni soru bildirimi gönderilemedi. CompanyId={CompanyId} CompanyExtensionId={CompanyExtensionId}", companyId, companyExtensionId);
        }
    }

    /// <inheritdoc />
    public async Task NotifyAiAnsweredAsync(Guid companyId, IReadOnlyCollection<Guid> questionIds, CancellationToken cancellationToken = default)
    {
        if (questionIds.Count == 0)
            return;

        try
        {
            using var scope = scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IPushNotificationPublisher>();
            if (!(await publisher.GetTypeStateAsync(companyId, MarketplaceQuestionPushTypes.AiAnswered, cancellationToken)).IsEnabled)
                return;

            // Cevaplanan soru artık açık değildir; cevap, pazaryerine gönderilen taslaktan okunur.
            var ids = questionIds.Distinct().ToList();
            var rows = await scope.ServiceProvider.GetRequiredService<IMarketplaceQuestionAiDraftRepository>()
                .GetWhere(d => d.CompanyId == companyId && ids.Contains(d.QuestionId) && d.Status == MarketplaceQuestionAiDraftStatuses.Sent, tracking: false)
                .OrderByDescending(d => d.Question.QuestionDate)
                .Select(d => new
                {
                    d.QuestionId,
                    d.Question.ProductName,
                    d.Question.QuestionText,
                    d.Question.ExpireDate,
                    PlatformName = d.Question.CompanyExtension.Extension.Name,
                    PlatformCode = d.Question.CompanyExtension.Extension.Code,
                    d.AnswerText
                })
                .ToListAsync(cancellationToken);
            if (rows.Count == 0)
                return;

            var answered = rows
                .Select(r => (Question: new QuestionSummary(r.QuestionId, r.ProductName, r.QuestionText, r.ExpireDate, r.PlatformName, r.PlatformCode), r.AnswerText))
                .ToList();

            if (answered.Count <= MaxSingleNotifications)
            {
                // Aynı etiket: telefondaki "yeni soru" bildirimi varsa cevaplı hâli onun yerine geçer.
                foreach (var (question, answerText) in answered)
                {
                    await publisher.PublishAsync(new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.AiAnswered,
                        $"AI cevapladı · {question.PlatformName}",
                        $"{Shorten(Summary(question), AnsweredQuestionMaxLength)} → {Compact(answerText)}",
                        $"{PlatformUrl(question.PlatformCode)}&tab=closed&question={question.Id}",
                        QuestionTag(question.Id), [question.Id.ToString()]), cancellationToken);
                }
                return;
            }

            var first = answered[0].Question;
            await publisher.PublishAsync(new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.AiAnswered,
                $"AI {answered.Count} soruyu cevapladı",
                $"{Shorten(Summary(first), AnsweredQuestionMaxLength)} ve {answered.Count - 1} soru daha. Cevapları Kapanan Sorular'da görebilirsiniz.",
                $"{ListUrl}?tab=closed&answerSource=ai_auto", "mq-answered",
                answered.Select(a => a.Question.Id.ToString()).ToList()), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "AI cevap bildirimi gönderilemedi. CompanyId={CompanyId}", companyId);
        }
    }

    /// <inheritdoc />
    public async Task NotifyAiHeldAsync(Guid companyId, IReadOnlyCollection<Guid> questionIds, CancellationToken cancellationToken = default)
    {
        if (questionIds.Count == 0)
            return;

        try
        {
            using var scope = scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IPushNotificationPublisher>();
            if (!(await publisher.GetTypeStateAsync(companyId, MarketplaceQuestionPushTypes.AiHeld, cancellationToken)).IsEnabled)
                return;

            var questions = await LoadQuestionsAsync(scope.ServiceProvider, companyId, questionIds, null, cancellationToken);
            if (questions.Count == 0)
                return;

            if (questions.Count <= MaxSingleNotifications)
            {
                foreach (var question in questions)
                {
                    await publisher.PublishAsync(new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.AiHeld,
                        $"AI cevabı kontrol bekliyor · {question.PlatformName}", Summary(question), PlatformUrl(question.PlatformCode),
                        QuestionTag(question.Id), [question.Id.ToString()]), cancellationToken);
                }
                return;
            }

            await publisher.PublishAsync(new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.AiHeld,
                $"{questions.Count} soru kontrolünüzü bekliyor",
                "Otomatik cevaplama bu soruların cevabını göndermedi; kontrol edip gönderebilirsiniz.",
                ListUrl, "mq-held", questions.Select(q => q.Id.ToString()).ToList()), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "AI bekletme bildirimi gönderilemedi. CompanyId={CompanyId}", companyId);
        }
    }

    /// <inheritdoc />
    public async Task<int> NotifyDeadlinesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IPushNotificationPublisher>();
            var state = await publisher.GetTypeStateAsync(companyId, MarketplaceQuestionPushTypes.Deadline, cancellationToken);
            if (!state.IsEnabled)
                return 0;

            var now = DateTime.UtcNow;
            var limit = now.AddHours(Math.Clamp(state.ParameterValue ?? DefaultDeadlineHours, 1, 24));
            var candidates = await scope.ServiceProvider.GetRequiredService<IMarketplaceQuestionRepository>()
                .GetWhere(q => q.CompanyId == companyId && q.ExpireDate > now && q.ExpireDate <= limit, tracking: false)
                .WhereOpen()
                .OrderBy(q => q.ExpireDate)
                .Select(q => new { q.Id, q.ExpireDate })
                .ToListAsync(cancellationToken);
            if (candidates.Count == 0)
                return 0;

            var published = await publisher.GetPublishedReferenceKeysAsync(companyId, MarketplaceQuestionPushTypes.Deadline,
                candidates.Select(c => c.Id.ToString()).ToList(), cancellationToken);
            var dueIds = candidates.Where(c => !published.Contains(c.Id.ToString())).Select(c => c.Id).ToList();
            if (dueIds.Count == 0)
                return 0;

            var questions = await LoadQuestionsAsync(scope.ServiceProvider, companyId, dueIds, null, cancellationToken);
            var nearest = questions.OrderBy(q => q.ExpireDate).First();
            var remaining = FormatRemaining(nearest.ExpireDate!.Value - now);

            var message = questions.Count == 1
                ? new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.Deadline,
                    $"Sorunun süresi dolmak üzere · {nearest.PlatformName}",
                    $"{remaining} kaldı · {Summary(nearest)}",
                    PlatformUrl(nearest.PlatformCode), QuestionTag(nearest.Id), [nearest.Id.ToString()])
                : new PushNotificationMessage(companyId, MarketplaceQuestionPushTypes.Deadline,
                    $"{questions.Count} sorunun süresi dolmak üzere",
                    $"En yakını {remaining} içinde doluyor. Acil sekmesinden cevaplayabilirsiniz.",
                    $"{ListUrl}?tab=urgent", "mq-deadline", questions.Select(q => q.Id.ToString()).ToList());

            await publisher.PublishAsync(message, cancellationToken);
            return questions.Count;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Süre bildirimi gönderilemedi. CompanyId={CompanyId}", companyId);
            return 0;
        }
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetDeadlineCandidateCompanyIdsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var now = DateTime.UtcNow;
        var limit = now.AddHours(24);
        return await scope.ServiceProvider.GetRequiredService<IMarketplaceQuestionRepository>()
            .GetWhere(q => q.ExpireDate > now && q.ExpireDate <= limit, tracking: false)
            .WhereOpen()
            .Select(q => q.CompanyId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>Pazaryerinde otomatik cevaplama gerçekten çalışıyor mu: açık, test modunda değil ve modeli tanımlı.</summary>
    private static Task<bool> IsAutoAnsweredAsync(IServiceProvider services, Guid companyExtensionId, CancellationToken cancellationToken)
    {
        var mappings = services.GetRequiredService<IMarketplaceQuestionAiModelMappingRepository>().GetAll(tracking: false);
        return services.GetRequiredService<IMarketplaceQuestionAiChannelSettingRepository>()
            .GetWhere(c => c.CompanyExtensionId == companyExtensionId && c.IsAutoAnswerEnabled && !c.IsTestMode, tracking: false)
            .AnyAsync(c => mappings.Any(m => m.ExtensionId == c.CompanyExtension.ExtensionId), cancellationToken);
    }

    /// <summary>Şirketin verilen açık soruları, soru tarihine göre (yeniden eskiye).</summary>
    private static async Task<List<QuestionSummary>> LoadQuestionsAsync(
        IServiceProvider services, Guid companyId, IReadOnlyCollection<Guid> questionIds,
        System.Linq.Expressions.Expression<Func<Extension.Domain.Entities.MarketplaceQuestion, bool>>? filter,
        CancellationToken cancellationToken)
    {
        var ids = questionIds.Distinct().ToList();
        var query = services.GetRequiredService<IMarketplaceQuestionRepository>()
            .GetWhere(q => q.CompanyId == companyId && ids.Contains(q.Id), tracking: false)
            .WhereOpen();
        if (filter is not null)
            query = query.Where(filter);

        return await query
            .OrderByDescending(q => q.QuestionDate)
            .Select(q => new QuestionSummary(q.Id, q.ProductName, q.QuestionText, q.ExpireDate,
                q.CompanyExtension.Extension.Name, q.CompanyExtension.Extension.Code))
            .ToListAsync(cancellationToken);
    }

    private static string Summary(QuestionSummary question)
    {
        var text = Compact(question.QuestionText);
        return string.IsNullOrWhiteSpace(question.ProductName) ? text : $"{question.ProductName.Trim()}: {text}";
    }

    /// <summary>Satır sonları ve fazla boşluklar tek boşluk olur.</summary>
    private static string Compact(string? text) =>
        string.Join(" ", (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Shorten(string text, int maxLength) =>
        text.Length <= maxLength ? text : $"{text[..(maxLength - 1)].TrimEnd()}…";

    private static string PlatformUrl(string platformCode) => $"{ListUrl}?platform={Uri.EscapeDataString(platformCode)}";

    private static string QuestionTag(Guid questionId) => $"mq-{questionId:N}";

    private static string FormatRemaining(TimeSpan remaining)
    {
        if (remaining.TotalHours >= 1)
            return $"{(int)remaining.TotalHours} saat";
        return $"{Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes))} dakika";
    }

    private sealed record QuestionSummary(Guid Id, string? ProductName, string? QuestionText, DateTime? ExpireDate, string PlatformName, string PlatformCode);
}
