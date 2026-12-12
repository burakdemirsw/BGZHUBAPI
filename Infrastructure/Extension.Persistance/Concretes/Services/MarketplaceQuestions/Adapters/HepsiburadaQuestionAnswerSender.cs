using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.MarketplaceQuestions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>
/// Hepsiburada Satıcıya Sor cevaplama (issues/{number}/answer). Cevap süresi 1 iş günüdür; süresi dolan soru
/// AutoClosed olur. Yanıt şeması belgelenmediği için cevap kimliği okunmaz, senkron metinle eşler.
/// </summary>
public sealed class HepsiburadaQuestionAnswerSender(IHepsiburadaService hepsiburadaService) : IMarketplaceQuestionAnswerSender
{
    public string ProviderCode => "hepsiburada";

    public int MaxAnswerLength => 2000;

    public async Task<string?> SendAsync(Guid companyId, string externalQuestionId, string text, CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(externalQuestionId, NumberStyles.None, CultureInfo.InvariantCulture, out var issueNumber))
            throw new InvalidOperationException($"Hepsiburada soru numarası sayı değil: {externalQuestionId}");

        var result = await hepsiburadaService.AnswerCustomerQuestionAsync(
            companyId, new HepsiburadaAnswerQuestionRequest(issueNumber, text), cancellationToken);

        if (!result.Success)
            throw new InvalidOperationException(result.ErrorMessage ?? "Hepsiburada cevabı kabul etmedi.");

        return null;
    }
}
