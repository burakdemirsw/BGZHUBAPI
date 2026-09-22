using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.MarketplaceQuestions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>
/// Trendyol müşteri sorularını (qna modülü, getQuestionFilter) ortak modele çevirir. Trendyol tarih filtresi
/// oluşturulma tarihine uygulanır ve en fazla 14 gün kabul eder; sayfa 0 tabanlı, en fazla 50 kayıttır.
/// </summary>
public sealed class TrendyolQuestionSourceAdapter(ITrendyolService trendyolService) : IMarketplaceQuestionSourceAdapter
{
    private const int PageSize = 50;

    public string ProviderCode => "trendyol";

    // Trendyol aralığı 14 günle sınırlar; sınırı milisaniye farkıyla aşmamak için bir dakika pay bırakılır.
    public TimeSpan? MaxWindow => TimeSpan.FromDays(14) - TimeSpan.FromMinutes(1);

    public bool IsModifiedDateWindow => false;

    public async Task<MarketplaceQuestionSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, int page, CancellationToken cancellationToken = default)
    {
        var query = new TrendyolQuestionQuery(
            StartDate: windowStart,
            EndDate: windowEnd,
            OrderByField: "CreatedDate",
            OrderByDirection: "ASC",
            Page: Math.Max(1, page) - 1,
            Size: PageSize);

        var response = await trendyolService.GetCustomerQuestionsAsync(companyId, query, cancellationToken);
        var questions = response?.Content ?? [];

        var hasMore = response?.TotalPages is { } totalPages
            ? page < totalPages
            : questions.Count >= PageSize;

        return new MarketplaceQuestionSourcePage(questions.Where(q => q.Id is > 0).Select(Map).ToList(), hasMore);
    }

    private static MarketplaceQuestionImport Map(TrendyolQuestion question)
    {
        var answers = new List<MarketplaceQuestionAnswerImport>();
        if (question.Answer is { } answer && !string.IsNullOrWhiteSpace(answer.Text))
            answers.Add(MapAnswer(answer, isRejected: false));
        if (question.RejectedAnswer is { } rejected && !string.IsNullOrWhiteSpace(rejected.Text))
            answers.Add(MapAnswer(rejected, isRejected: true));

        return new MarketplaceQuestionImport(
            question.Id!.Value.ToString(CultureInfo.InvariantCulture),
            question.Text?.Trim() ?? string.Empty,
            question.Status,
            FromUnixMilliseconds(question.CreationDate) ?? DateTime.UtcNow,
            JsonSerializer.Serialize(question))
        {
            // Müşteri adını gizlemiş sorularda ad gösterilmez.
            CustomerName = question.IsUserNameShown == false ? null : question.UserName,
            ExternalCustomerId = question.CustomerId?.ToString(CultureInfo.InvariantCulture),
            ProductName = question.ProductName,
            ProductCode = question.ProductMainId,
            ProductUrl = question.WebUrl,
            ImageUrl = question.ImageUrl,
            IsPublic = question.IsPublic,
            Answers = answers
        };
    }

    private static MarketplaceQuestionAnswerImport MapAnswer(TrendyolQuestionAnswer answer, bool isRejected) =>
        new(
            answer.Id?.ToString(CultureInfo.InvariantCulture),
            answer.Text!.Trim(),
            FromUnixMilliseconds(answer.CreationDate),
            isRejected,
            isRejected ? answer.Reason : null);

    private static DateTime? FromUnixMilliseconds(long? milliseconds) =>
        milliseconds is > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds.Value).UtcDateTime : null;
}
