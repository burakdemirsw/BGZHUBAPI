using System;
using System.Threading;
using System.Threading.Tasks;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Bir pazaryerinin soru cevaplama ucunu ortak sözleşmeye çeviren adaptör. Yeni pazaryeri eklemek
/// yalnızca bu arayüzün bir uygulamasını kaydetmektir.
/// </summary>
public interface IMarketplaceQuestionAnswerSender
{
    /// <summary>ExtensionDefinitions.Code ile aynı (küçük harf).</summary>
    string ProviderCode { get; }

    /// <summary>Sağlayıcının kabul ettiği en uzun cevap (karakter).</summary>
    int MaxAnswerLength { get; }

    /// <summary>
    /// Cevabı gönderir; sağlayıcı cevap kimliği döndürüyorsa onu, döndürmüyorsa null döner.
    /// Sağlayıcı cevabı reddederse <see cref="InvalidOperationException"/> fırlatır; soru sağlayıcıda zaten
    /// cevaplanmışsa (tanıyabiliyorsa) <see cref="MarketplaceQuestionAlreadyAnsweredException"/>.
    /// </summary>
    Task<string?> SendAsync(Guid companyId, string externalQuestionId, string text, CancellationToken cancellationToken = default);
}
