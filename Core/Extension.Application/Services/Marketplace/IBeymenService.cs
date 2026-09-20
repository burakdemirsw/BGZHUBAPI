using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Beymen sipariş okuma ve müşteri soru-cevap operasyonları.
/// </summary>
public interface IBeymenService
{
    /// <summary>
    /// Beymen siparişlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, BeymenOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tarih aralığındaki siparişleri tarayıp ad veya telefon ile eşleşen müşteri profillerini türetir.
    /// </summary>
    Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, BeymenCustomerQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Beymen müşteri sorularını ürün, marka, durum ve tarih aralığına göre listeler.
    /// </summary>
    Task<MarketplaceToolResult> GetCustomerQuestionsAsync(Guid companyId, BeymenQuestionQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Beymen'de bir müşteri sorusunu yanıtlar. Yazma işlemidir; yanıt müşteriye yayınlanır.
    /// </summary>
    Task<MarketplaceToolResult> AnswerCustomerQuestionAsync(Guid companyId, BeymenAnswerQuestionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Beymen'de bir müşteri sorusu için sorun bildirir. Yazma işlemidir; soru Beymen incelemesine düşer.
    /// </summary>
    Task<MarketplaceToolResult> ReportQuestionIssueAsync(Guid companyId, BeymenReportQuestionIssueRequest request, CancellationToken cancellationToken = default);
}
