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
/// Beymen soru cevaplama (POST /questions/{id}/answer). Beymen başarıda gövdesiz 200 döner, cevap kimliği vermez.
/// Belgede uzunluk sınırı yazmaz; öteki pazaryerleriyle aynı 2000 karakter uygulanır. Ret nedeni ham JSON yerine
/// Beymen'in kendi mesajıyla iletilir.
/// </summary>
public sealed class BeymenQuestionAnswerSender(IBeymenService beymenService) : IMarketplaceQuestionAnswerSender
{
    public string ProviderCode => "beymen";

    public int MaxAnswerLength => 2000;

    public async Task<string?> SendAsync(Guid companyId, string externalQuestionId, string text, CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(externalQuestionId, NumberStyles.None, CultureInfo.InvariantCulture, out var questionId))
            throw new InvalidOperationException($"Beymen soru kimliği sayı değil: {externalQuestionId}");

        var result = await beymenService.AnswerCustomerQuestionAsync(
            companyId, new BeymenAnswerQuestionRequest(questionId, text), cancellationToken);

        if (!result.Success)
        {
            var errorText = result.ErrorMessage ?? "Beymen cevabı kabul etmedi.";
            throw new InvalidOperationException(ReadBeymenMessage(errorText) is { } message ? $"Beymen: {message}" : errorText);
        }

        return null;
    }

    /// <summary>
    /// "Beymen API hata: 400 - {json}" metnindeki ilk hata mesajını okur. Beymen hataları
    /// <c>{"errors": {"İstisnaAdı": ["mesaj"]}}</c> biçimindedir; okunamazsa null.
    /// </summary>
    private static string? ReadBeymenMessage(string errorText)
    {
        var start = errorText.IndexOf('{');
        if (start < 0)
            return null;

        try
        {
            using var document = JsonDocument.Parse(errorText[start..]);
            if (!document.RootElement.TryGetProperty("errors", out var errors) || errors.ValueKind != JsonValueKind.Object)
                return null;

            var message = errors.EnumerateObject()
                .SelectMany(p => p.Value.ValueKind == JsonValueKind.Array ? p.Value.EnumerateArray() : Enumerable.Empty<JsonElement>())
                .Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => e.GetString()?.Trim())
                .FirstOrDefault(m => !string.IsNullOrEmpty(m));
            return message;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
