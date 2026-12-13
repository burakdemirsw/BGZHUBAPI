using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.Helpers.SizeAdvice;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <inheritdoc />
public sealed partial class MarketplaceQuestionSizeAdviceService(
    IMarketplaceQuestionRepository questionRepository,
    IOptions<SizeAdviceOptions> options) : IMarketplaceQuestionSizeAdviceService
{
    private static readonly Dictionary<string, string> ConfidenceTexts = new(StringComparer.Ordinal)
    {
        [SizeConfidences.High] = "yüksek",
        [SizeConfidences.Medium] = "orta",
        [SizeConfidences.Low] = "düşük",
    };

    /// <inheritdoc />
    public async Task<MarketplaceQuestionSizeAdvice?> AdviseAsync(
        Guid companyId,
        MarketplaceQuestionProductContext product,
        string questionText,
        IEnumerable<string> previousQuestions,
        CancellationToken cancellationToken = default)
    {
        if (!SizeQuestionRegex().IsMatch(GarmentText.Fold(questionText)))
            return null;

        var body = previousQuestions.Reverse().Aggregate(
            MarketplaceQuestionBodyText.Parse(questionText),
            (current, previous) => current.FillFrom(MarketplaceQuestionBodyText.Parse(previous)));
        var kind = GarmentType.Of(product.SizeProduct.Name, product.SizeProduct.Category);
        if (kind == GarmentKind.Unsupported || !SizeCalculator.HasEnoughInput(kind, body.HeightCm, body.WeightKg, body.Measured))
            return null;

        var isMale = GarmentType.IsMale(null, product.Gender)
            ?? GarmentType.IsMale(product.SizeProduct.Name, product.SizeProduct.Category)
            ?? await IsMaleStoreAsync(companyId, cancellationToken);
        var advice = SizeAdvisor.Advise(
            product.SizeProduct,
            new SizeAdviceCustomer(body.HeightCm, body.WeightKg, body.Measured, isMale, body.Preference),
            options.Value.SizeStepCm);

        return advice.Choice is { } choice
            ? new MarketplaceQuestionSizeAdvice(
                Describe(body), choice.Size, choice.Confidence, choice.Summary, choice.Reasons, advice.IsInStock,
                choice.AlternativeSize, choice.AlternativeNote)
            : null;
    }

    /// <summary>Güven düzeyinin yazısı (AI'a verilen metin ve AI Geçmişi).</summary>
    public static string ConfidenceText(string confidence) => ConfidenceTexts.GetValueOrDefault(confidence, confidence);

    /// <summary>
    /// Taslağın neden kontrol istediği; sorun yoksa null. Güven düşükse, üründe uygun beden yoksa ya da AI hesaplanandan
    /// başka beden yazdıysa cevap kendiliğinden gönderilmez.
    /// </summary>
    public static string? FindReviewReason(MarketplaceQuestionSizeAdvice advice, string answer)
    {
        if (advice.Size is null)
            return "Beden hesabına göre üründe müşteriye uygun beden yok; cevabı kontrol edin.";
        if (advice.Confidence == SizeConfidences.Low)
            return $"Beden hesabının güveni düşük ({advice.Size}); bedeni kontrol edin.";
        return MentionsSize(answer, advice.Size) ? null : $"Cevapta hesaplanan beden ({advice.Size}) yazmıyor; bedeni kontrol edin.";
    }

    /// <summary>Cevap bedeni adıyla ya da karşılığıyla (M = 38) yazıyor mu. Tek bedende aranmaz: "standart", "tek beden" diye yazılır.</summary>
    private static bool MentionsSize(string answer, string size)
    {
        // "S/M", "36-38" olduğu gibi aranır; tek adlar kelime kelime okunur ("XL" ararken "2XL" bulunmasın).
        if (size.IndexOfAny(['/', '-']) >= 0 && answer.Contains(size, StringComparison.OrdinalIgnoreCase))
            return true;

        return new[] { false, true }
            .Select(isMale => (IsMale: isMale, Size: SizeScale.Parse(size, isMale)))
            .Where(s => s.Size is not null)
            .Any(s => s.Size!.IsOneSize
                || SizeNameRegex().Matches(answer).Any(m => SizeScale.Parse(m.Value, s.IsMale) is { IsOneSize: false } found && found.Rank == s.Size.Rank));
    }

    private static string Describe(MarketplaceQuestionBody body)
    {
        (string Format, double? Value)[] parts =
        [
            ("{0} cm boy", body.HeightCm), ("{0} kg", body.WeightKg),
            ("göğüs {0} cm", body.Measured.Chest), ("bel {0} cm", body.Measured.Waist), ("basen {0} cm", body.Measured.Hip),
        ];
        var text = string.Join(", ", parts
            .Where(p => p.Value is not null)
            .Select(p => string.Format(CultureInfo.InvariantCulture, p.Format, p.Value!.Value.ToString("0.#", CultureInfo.GetCultureInfo("tr-TR")))));
        return body.Preference switch
        {
            SizePreferences.Slim => $"{text}, oturan duruş istiyor",
            SizePreferences.Loose => $"{text}, rahat duruş istiyor",
            _ => text,
        };
    }

    /// <summary>Ürünün cinsiyeti yazmıyorsa mağazanın sorularındaki ürünlere bakılır; ikisini de satan mağazada null (hesap yapılmaz).</summary>
    private async Task<bool?> IsMaleStoreAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var products = questionRepository.GetWhere(q => q.CompanyId == companyId && q.ProductName != null, tracking: false);
        var sellsMale = await products.AnyAsync(q => q.ProductName!.Contains("erkek"), cancellationToken);
        var sellsFemale = await products.AnyAsync(q => q.ProductName!.Contains("elbise") || q.ProductName.Contains("kadın"), cancellationToken);
        return sellsMale == sellsFemale ? null : sellsMale;
    }

    /// <summary>Beden sorusu; "kargo ne zaman gelir" gibi soruda eski sorunun ölçüsüyle hesap yapılmaz.</summary>
    [GeneratedRegex(@"(?<!manken\w*\s)be?d[ea]?n|benden|razmer|\bnumara|\b(?:x{0,3}[sl]|m|[2-5]xl|std|standart)\b|\bol(?:ur|sun|maz|mali)|\buy(?:ar|gun)|\bdar\b|\bbol\b|\bbuyuk|\bkucuk|\boner|\balma(?:li|m)|\bkac\b|\d\s*(?:k[iı]?lo|kg|kq)")]
    private static partial Regex SizeQuestionRegex();

    /// <summary>Cevaptaki beden adları; küçük harf yalnız "beden"den önce sayılır ("m beden").</summary>
    [GeneratedRegex(@"(?<![\p{L}\d])(?:[2-5]XL|X{0,3}[SL]|M|[3-6]\d|(?i:[2-5]xl|x{0,3}[sl]|m)(?=\s+beden))(?![\p{L}\d])")]
    private static partial Regex SizeNameRegex();
}
