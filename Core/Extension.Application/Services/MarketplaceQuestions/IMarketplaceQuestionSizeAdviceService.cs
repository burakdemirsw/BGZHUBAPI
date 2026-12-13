using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>Pazaryeri sorusunda yazan ölçülerden beden hesabı (site asistanıyla aynı hesap).</summary>
public interface IMarketplaceQuestionSizeAdviceService
{
    /// <summary>
    /// Soru beden sormuyorsa, ölçü okunamıyorsa ya da ürüne beden önerilemiyorsa null döner; AI o zaman yalnız kendi
    /// talimatıyla cevaplar. <paramref name="previousQuestions"/> aynı müşterinin aynı üründeki eski sorularıdır (eskiden
    /// yeniye); bu soruda yazmayan ölçü onlardan tamamlanır.
    /// </summary>
    Task<MarketplaceQuestionSizeAdvice?> AdviseAsync(
        Guid companyId,
        MarketplaceQuestionProductContext product,
        string questionText,
        IEnumerable<string> previousQuestions,
        CancellationToken cancellationToken = default);
}
