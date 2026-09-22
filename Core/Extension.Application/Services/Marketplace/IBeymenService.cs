using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Beymen sipariş ve ürün okuma, müşteri soru-cevap operasyonları.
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
    /// Beymen ürünlerini barkod, model kodu, stok kodu ve durum filtresiyle sayfalı listeler.
    /// </summary>
    Task<BeymenProductListResponse> GetProductsAsync(Guid companyId, BeymenProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün koduna göre ürünleri tüm sayfalarıyla getirir. Kod önce model kodu (tüm renk/beden varyantları),
    /// bulunamazsa stok kodu olarak aranır.
    /// </summary>
    Task<List<BeymenCatalogProduct>> GetProductsByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkoda göre ürünü getirir.
    /// </summary>
    Task<List<BeymenCatalogProduct>> GetProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tarih aralığındaki siparişlerde geçen modellerin ürün kartlarını getirir (Beymen ürün API'sinde tarih filtresi yoktur).
    /// </summary>
    Task<BeymenProductDateRangeResponse> GetProductsByDateRangeAsync(Guid companyId, BeymenProductDateRangeQuery query, CancellationToken cancellationToken = default);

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
