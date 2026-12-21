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
/// Beymen müşteri sorularını (GET /questions/filter) ortak modele çevirir. Sayfa 0 tabanlıdır; tarih filtresi
/// oluşturulma tarihine uygulanır ve gün hassasiyetindedir. Beymen tarihleri saat dilimsiz (Türkiye saati) döner.
///
/// Soruda tek cevap alanı (answer) vardır; durum Reddedildi (Rejected) ise o cevap reddedilmiş sayılır. Durum sayısaldır
/// (QnAStatus 0-5), normalize karşılığı dbo.MarketplaceQuestionStatusMappings'tedir.
/// </summary>
public sealed class BeymenQuestionSourceAdapter(IBeymenService beymenService) : IMarketplaceQuestionSourceAdapter
{
    // BeymenService soru listesinde sayfa başına en fazla 100 kabul eder.
    private const int PageSize = 100;
    private const string TurkeyTimeZoneId = "Europe/Istanbul";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public string ProviderCode => "beymen";

    public TimeSpan? MaxWindow => null;

    public bool IsModifiedDateWindow => false;

    public async Task<MarketplaceQuestionSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, int page, CancellationToken cancellationToken = default)
    {
        // Filtre gün hassasiyetinde ve hangi saat dilimine uygulandığı belgelenmemiş: başlangıç UTC gününe (Türkiye gününden
        // erken ya da eşit), bitiş Türkiye gününün ertesine genişletilir; pencerenin bütün soruları iki yorumda da gelir.
        var query = new BeymenQuestionQuery(
            StartDate: windowStart.Date,
            EndDate: ToTurkeyTime(windowEnd).Date.AddDays(1),
            Page: Math.Max(1, page) - 1,
            Size: PageSize);

        var result = await beymenService.GetCustomerQuestionsAsync(companyId, query, cancellationToken);
        if (!result.Success)
            throw new InvalidOperationException(result.ErrorMessage ?? "Beymen soru listesi alınamadı.");

        var response = string.IsNullOrWhiteSpace(result.DataJson)
            ? null
            : JsonSerializer.Deserialize<BeymenQuestionResponse>(result.DataJson, JsonOptions);
        var questions = response?.Items ?? [];

        var hasMore = response?.PageCount is { } pageCount
            ? page < pageCount
            : questions.Count >= PageSize;

        return new MarketplaceQuestionSourcePage(questions.Where(q => q.Id is > 0).Select(Map).ToList(), hasMore);
    }

    private static MarketplaceQuestionImport Map(BeymenQuestion question)
    {
        var answers = new List<MarketplaceQuestionAnswerImport>();
        if (!string.IsNullOrWhiteSpace(question.Answer))
        {
            answers.Add(new MarketplaceQuestionAnswerImport(
                null,
                question.Answer.Trim(),
                ToUtc(question.ActionDate),
                IsRejected: question.Status == (int)BeymenQuestionStatus.Rejected));
        }

        return new MarketplaceQuestionImport(
            question.Id!.Value.ToString(CultureInfo.InvariantCulture),
            question.Question?.Trim() ?? string.Empty,
            question.Status?.ToString(CultureInfo.InvariantCulture),
            ToUtc(question.CreatedDate) ?? DateTime.UtcNow,
            JsonSerializer.Serialize(question))
        {
            ProductName = ProductName(question),
            ProductCode = question.ModelCode?.Trim(),
            ImageUrl = question.ImageUrl,
            ExpireDate = ToUtc(question.MaxPermittedResponseTime),
            // Pencere oluşturulma tarihine uygulandığından (Trendyol gibi) kaldığı yer soru tarihinden ilerler;
            // son aksiyon tarihi yazılmaz.
            Answers = answers
        };
    }

    /// <summary>Beymen soruyu ürünün renk / beden seçeneğine bağlar; seçenek ürün adının yanına yazılır.</summary>
    private static string? ProductName(BeymenQuestion question)
    {
        var option = string.Join(" / ", new[] { question.Color, question.Size }
            .Select(v => v?.Trim())
            .Where(v => !string.IsNullOrEmpty(v)));
        var name = question.ProductName?.Trim();

        if (string.IsNullOrEmpty(name))
            return option.Length > 0 ? option : null;
        return option.Length > 0 ? $"{name} ({option})" : name;
    }

    private static DateTime? ToUtc(DateTime? value)
    {
        if (value is not { } date)
            return null;

        return date.Kind switch
        {
            DateTimeKind.Utc => date,
            DateTimeKind.Local => date.ToUniversalTime(),
            _ => TimeZoneInfo.ConvertTimeToUtc(date, TurkeyTimeZone())
        };
    }

    private static DateTime ToTurkeyTime(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? TimeZoneInfo.ConvertTimeFromUtc(value, TurkeyTimeZone()) : value;

    private static TimeZoneInfo TurkeyTimeZone() => TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId);
}
