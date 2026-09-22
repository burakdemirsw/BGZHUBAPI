using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// İdefix ürün, stok/fiyat, sipariş (sevkiyat), fatura linki, iade, ürün sorusu ve sipariş sorusu operasyonları.
/// Yanıt şemaları sağlayıcıdan geldiği gibi (ham JSON) döner.
/// </summary>
public interface IIdefixService
{
    /// <summary>
    /// Ürün havuzuna gönderilen ürünleri barkod ve durum filtresiyle sayfalı listeler.
    /// </summary>
    Task<MarketplaceToolResult> GetProductsAsync(Guid companyId, IdefixProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Onaylı ürünlere barkod bazlı stok ve fiyat gönderir. Yazma işlemidir; işlem asenkron yürür ve batchRequestId döner.
    /// </summary>
    Task<MarketplaceToolResult> UploadInventoryAsync(Guid companyId, IdefixInventoryUploadRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stok ve fiyat gönderiminin kalem bazlı sonucunu batchRequestId ile sorgular.
    /// </summary>
    Task<MarketplaceToolResult> GetInventoryResultAsync(Guid companyId, IdefixInventoryResultQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ödeme kontrolünden geçmiş sevkiyatları (satıcı bazlı siparişleri) filtreyle listeler.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IdefixOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Satıcının kestiği e-Arşiv / e-Fatura linkini sevkiyata iletir. Yazma işlemidir.
    /// </summary>
    Task<MarketplaceToolResult> SendInvoiceLinkAsync(Guid companyId, IdefixInvoiceLinkRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade talebi oluşan sevkiyatları listeler.
    /// </summary>
    Task<MarketplaceToolResult> GetClaimsAsync(Guid companyId, IdefixClaimQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün (müşteri) sorularını barkod ve tarih aralığıyla listeler.
    /// </summary>
    Task<MarketplaceToolResult> GetCustomerQuestionsAsync(Guid companyId, IdefixQuestionQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tek bir ürün sorusunu id ile getirir.
    /// </summary>
    Task<MarketplaceToolResult> GetCustomerQuestionAsync(Guid companyId, IdefixQuestionIdQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sorusunu yanıtlar. Yazma işlemidir; yanıt müşteriye yayınlanır.
    /// </summary>
    Task<MarketplaceToolResult> AnswerCustomerQuestionAsync(Guid companyId, IdefixAnswerQuestionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş sorularını sipariş, sevkiyat, durum ve tarih aralığıyla listeler.
    /// </summary>
    Task<MarketplaceToolResult> GetOrderQuestionsAsync(Guid companyId, IdefixOrderQuestionQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tek bir sipariş sorusunu id ile getirir.
    /// </summary>
    Task<MarketplaceToolResult> GetOrderQuestionAsync(Guid companyId, IdefixQuestionIdQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş sorusunu yanıtlar. Yazma işlemidir; yanıt müşteriye iletilir.
    /// </summary>
    Task<MarketplaceToolResult> AnswerOrderQuestionAsync(Guid companyId, IdefixAnswerOrderQuestionRequest request, CancellationToken cancellationToken = default);
}
