using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Kaydedilmiş pazaryeri sorularını şirket bazında listeler ve cevaplarıyla birlikte getirir.
/// </summary>
public sealed class MarketplaceQuestionService(
    IMarketplaceQuestionRepository questionRepository,
    IMarketplaceQuestionStatusRepository statusRepository,
    IMarketplaceQuestionSyncStateRepository syncStateRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    IMarketplaceQuestionAiDraftRepository aiDraftRepository,
    IMarketplaceQuestionAiSettingRepository aiSettingRepository) : IMarketplaceQuestionService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 200;

    /// <inheritdoc />
    public async Task<MarketplaceQuestionPlatformSummaryResponse> GetPlatformsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            throw AppErrors.MarketplaceQuestionInvalidRequest("CompanyId zorunludur.");

        var companyQuestions = questionRepository.GetWhere(q => q.CompanyId == companyId, tracking: false);
        var companySyncStates = syncStateRepository.GetWhere(s => s.CompanyId == companyId, tracking: false);

        // Henüz sorusu gelmemiş ama senkronu açılmış platform da panelde 0 ile görünsün.
        var platforms = await companyExtensionRepository
            .GetWhere(ce => ce.CompanyId == companyId, tracking: false)
            .Where(ce => companySyncStates.Any(s => s.CompanyExtensionId == ce.Id)
                || companyQuestions.Any(q => q.CompanyExtensionId == ce.Id))
            .OrderBy(ce => ce.Priority).ThenBy(ce => ce.Extension.Name)
            .Select(ce => new { ce.Id, ce.ExtensionId, ce.Extension.Code, ce.Extension.Name, ce.Extension.PhotoUrl, ce.IsEnabled })
            .ToListAsync(cancellationToken);

        var counts = await companyQuestions
            .Select(q => new { q.CompanyExtensionId, IsOpen = q.Status != null && q.Status.IsOpen })
            .GroupBy(q => q.CompanyExtensionId)
            .Select(g => new { CompanyExtensionId = g.Key, TotalCount = g.Count(), OpenCount = g.Count(q => q.IsOpen) })
            .ToDictionaryAsync(c => c.CompanyExtensionId, cancellationToken);

        var items = platforms
            .Select(p =>
            {
                var count = counts.GetValueOrDefault(p.Id);
                return new MarketplaceQuestionPlatformResponse(
                    p.Id, p.ExtensionId, p.Code, p.Name, p.PhotoUrl, p.IsEnabled,
                    count?.OpenCount ?? 0, count?.TotalCount ?? 0);
            })
            .ToList();

        var now = DateTime.UtcNow;
        var urgentCount = await companyQuestions.WhereUrgent(now).CountAsync(cancellationToken);
        var testDraftCount = await companyQuestions
            .WhereTestDraftPending(aiDraftRepository.GetAll(tracking: false), now)
            .CountAsync(cancellationToken);

        return new MarketplaceQuestionPlatformSummaryResponse(items.Sum(p => p.OpenCount), items.Sum(p => p.TotalCount), items, urgentCount, testDraftCount);
    }

    /// <inheritdoc />
    public async Task<PagedResult<MarketplaceQuestionListItemResponse>> GetPagedAsync(MarketplaceQuestionListRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.CompanyId == Guid.Empty)
            throw AppErrors.MarketplaceQuestionInvalidRequest("CompanyId zorunludur.");

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = request.PageSize <= 0 ? DefaultPageSize : Math.Min(request.PageSize, MaxPageSize);

        var query = questionRepository.GetWhere(q => q.CompanyId == request.CompanyId, tracking: false);
        var drafts = aiDraftRepository.GetAll(tracking: false);

        if (!string.IsNullOrWhiteSpace(request.ProviderCode))
        {
            var providerCode = request.ProviderCode.Trim();
            query = query.Where(q => q.CompanyExtension.Extension.Code == providerCode);
        }

        if (!string.IsNullOrWhiteSpace(request.StatusCode))
        {
            var statusCode = request.StatusCode.Trim();
            query = query.Where(q => q.StatusCode == statusCode);
        }

        // Durumu eşlenemeyen soru açık sayılmaz; açık listesi yalnızca cevap bekleyenleri gösterir.
        if (request.IsOpen is { } isOpen)
            query = isOpen
                ? query.WhereOpen()
                : query.Where(q => q.Status == null || !q.Status.IsOpen);

        if (request.IsUrgent == true)
            query = query.WhereUrgent(DateTime.UtcNow);

        if (request.HasTestDraft == true)
            query = query.WhereTestDraftPending(drafts, DateTime.UtcNow);

        if (!string.IsNullOrWhiteSpace(request.ProductCode))
        {
            var productCode = request.ProductCode.Trim();
            query = query.Where(q => q.ProductCode == productCode);
        }

        if (!string.IsNullOrWhiteSpace(request.ExternalCustomerId))
        {
            var customerId = request.ExternalCustomerId.Trim();
            query = query.Where(q => q.ExternalCustomerId == customerId);
        }

        if (request.ExcludeQuestionId is { } excludeId)
            query = query.Where(q => q.Id != excludeId);

        if (MarketplaceQuestionAnswerSources.ResolveFilter(request.AnswerSource) is { } sources)
            query = query.Where(q => q.Answers.Any(a => !a.IsRejected && sources.Contains(a.Source)));

        if (request.StartDate.HasValue)
            query = query.Where(q => q.QuestionDate >= request.StartDate.Value);
        if (request.EndDate.HasValue)
            query = query.Where(q => q.QuestionDate <= request.EndDate.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(q => q.QuestionText.Contains(term)
                || q.ExternalQuestionId == term
                || (q.ProductName != null && q.ProductName.Contains(term))
                || (q.ProductCode != null && q.ProductCode.Contains(term))
                || (q.CustomerName != null && q.CustomerName.Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var ordered = string.Equals(request.SortBy?.Trim(), MarketplaceQuestionUrgency.SortByDeadline, StringComparison.OrdinalIgnoreCase)
            ? query.OrderByDeadline()
            : query.OrderByDescending(q => q.QuestionDate);
        var items = await ordered
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new MarketplaceQuestionListItemResponse(
                q.Id,
                q.CompanyExtensionId,
                q.CompanyExtension.Extension.Code,
                q.CompanyExtension.Extension.Name,
                q.CompanyExtension.Extension.PhotoUrl,
                q.ExternalQuestionId,
                q.QuestionText,
                q.StatusCode,
                q.Status != null ? q.Status.Name : null,
                q.SourceStatus,
                q.Status != null && q.Status.IsOpen,
                q.CustomerName,
                q.ProductName,
                q.ProductCode,
                q.ImageUrl,
                q.QuestionDate,
                q.ExpireDate,
                q.Answers.Count,
                q.Answers
                    .Where(a => !a.IsRejected)
                    .OrderByDescending(a => a.AnswerDate ?? a.CreatedDate)
                    .Select(a => a.Source)
                    .FirstOrDefault(),
                q.Answers
                    .Where(a => !a.IsRejected)
                    .OrderByDescending(a => a.AnswerDate ?? a.CreatedDate)
                    .Select(a => a.AnsweredByUser != null ? a.AnsweredByUser.Name + " " + a.AnsweredByUser.LastName : null)
                    .FirstOrDefault(),
                drafts.Any(d => d.QuestionId == q.Id
                    && d.IsTestMode
                    && d.Status == MarketplaceQuestionAiDraftStatuses.PendingReview)))
            .ToListAsync(cancellationToken);

        return PagedResult<MarketplaceQuestionListItemResponse>.Create(items, pageNumber, pageSize, totalCount);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionDetailResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var question = await questionRepository
            .GetWhere(q => q.Id == id, tracking: false)
            .Include(q => q.Status)
            .Include(q => q.CompanyExtension).ThenInclude(ce => ce.Extension)
            .Include(q => q.Answers).ThenInclude(a => a.AnsweredByUser)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.MarketplaceQuestionNotFound;

        var aiDraft = await aiDraftRepository
            .GetWhere(d => d.QuestionId == id, tracking: false)
            .Select(d => new MarketplaceQuestionAiDraftInfo(
                d.Status, d.AnswerText, d.Category, d.NeedsReview, d.ReviewReason, d.HasProductInfo,
                d.Model, d.IsAutoSent, d.SentDate, d.ErrorMessage, d.CreatedDate, d.IsTestMode))
            .FirstOrDefaultAsync(cancellationToken);

        // Cevap alanı gönderilirken eklenecek metni gösterir; ekleme MarketplaceQuestionAnswerService'tedir.
        var manualFooter = await aiSettingRepository
            .GetWhere(s => s.CompanyId == question.CompanyId && s.AddFooterToManualAnswers, tracking: false)
            .Select(s => s.AnswerFooter)
            .FirstOrDefaultAsync(cancellationToken);

        return new MarketplaceQuestionDetailResponse(
            question.Id,
            question.CompanyId,
            question.CompanyExtensionId,
            question.CompanyExtension.Extension.Code,
            question.CompanyExtension.Extension.Name,
            question.CompanyExtension.Extension.PhotoUrl,
            question.ExternalQuestionId,
            question.QuestionText,
            question.Subject,
            question.StatusCode,
            question.Status?.Name,
            question.SourceStatus,
            question.Status?.IsOpen == true,
            question.CustomerName,
            question.ExternalCustomerId,
            question.ProductName,
            question.ProductCode,
            question.Barcode,
            question.ProductUrl,
            question.ImageUrl,
            question.OrderNumber,
            question.IsPublic,
            question.QuestionDate,
            question.ExpireDate,
            question.SourceLastModifiedDate,
            question.LastSyncedDate,
            question.Answers
                .OrderBy(a => a.AnswerDate ?? a.CreatedDate)
                .Select(a => new MarketplaceQuestionAnswerResponse(
                    a.Id, a.ExternalAnswerId, a.AnswerText, a.AnswerDate, a.IsRejected, a.RejectReason, a.AnsweredByUserId,
                    a.Source, a.IsAiDraftUnchanged,
                    a.AnsweredByUser is null ? null : $"{a.AnsweredByUser.Name} {a.AnsweredByUser.LastName}".Trim()))
                .ToList(),
            aiDraft,
            MarketplaceQuestionAiPromptBuilder.NormalizeAnswerFooter(manualFooter));
    }

    /// <inheritdoc />
    public Task<List<MarketplaceQuestionStatusResponse>> GetStatusesAsync(CancellationToken cancellationToken = default) =>
        statusRepository
            .GetWhere(s => s.IsActive, tracking: false)
            .OrderBy(s => s.SortOrder)
            .Select(s => new MarketplaceQuestionStatusResponse(s.Code, s.Name, s.IsOpen, s.SortOrder))
            .ToListAsync(cancellationToken);
}
