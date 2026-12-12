using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.MarketplaceQuestions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>
/// Trendyol soru cevaplama (qna createAnswer). Yalnızca WAITING_FOR_ANSWER durumundaki sorular cevaplanır;
/// metin 10-2000 karakter olmalıdır (TrendyolService doğrular). Trendyol'un ret nedeni ham JSON yerine
/// kendi mesajıyla iletilir; soru zaten cevaplanmışsa <see cref="MarketplaceQuestionAlreadyAnsweredException"/>.
/// </summary>
public sealed class TrendyolQuestionAnswerSender(ITrendyolService trendyolService) : IMarketplaceQuestionAnswerSender
{
    // Trendyol BusinessRuleException anahtarı: soru Trendyol'da (ör. satıcı panelinden) zaten cevaplanmış.
    private const string AlreadyAnsweredKey = "business.rule.question.has.already.answered";

    public string ProviderCode => "trendyol";

    public int MaxAnswerLength => 2000;

    public async Task<string?> SendAsync(Guid companyId, string externalQuestionId, string text, CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(externalQuestionId, NumberStyles.None, CultureInfo.InvariantCulture, out var questionId))
            throw new InvalidOperationException($"Trendyol soru kimliği sayı değil: {externalQuestionId}");

        try
        {
            var response = await trendyolService.AnswerCustomerQuestionAsync(
                companyId, new TrendyolAnswerQuestionRequest(questionId, text), cancellationToken);

            return response?.AnswerId?.ToString(CultureInfo.InvariantCulture);
        }
        catch (InvalidOperationException ex) when (ex is not MarketplaceQuestionAlreadyAnsweredException)
        {
            var (key, message) = ReadTrendyolError(ex.Message);
            if (string.Equals(key, AlreadyAnsweredKey, StringComparison.OrdinalIgnoreCase))
                throw new MarketplaceQuestionAlreadyAnsweredException(message ?? "Bu soru Trendyol'da daha önce cevaplanmış.", ex);
            if (message is not null)
                throw new InvalidOperationException($"Trendyol: {message}", ex);
            throw;
        }
    }

    /// <summary>
    /// "Trendyol API hata: 400 - {json}" metnindeki ilk hatanın anahtarını ve mesajını okur; JSON yoksa (null, null).
    /// </summary>
    private static (string? Key, string? Message) ReadTrendyolError(string errorText)
    {
        var start = errorText.IndexOf('{');
        if (start < 0)
            return (null, null);

        try
        {
            using var document = JsonDocument.Parse(errorText[start..]);
            if (!document.RootElement.TryGetProperty("errors", out var errors) || errors.ValueKind != JsonValueKind.Array)
                return (null, null);

            var first = errors.EnumerateArray().FirstOrDefault();
            if (first.ValueKind != JsonValueKind.Object)
                return (null, null);

            var key = first.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString() : null;
            var message = first.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            return (key, string.IsNullOrWhiteSpace(message) ? null : message.Trim());
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }
}
