using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// n11 sipariş, ürün, kategori, müşteri sorusu, iade ve fatura linki operasyonları.
/// Sipariş/ürün/kategori REST, soru/iade/fatura linki SOAP servislerindedir; hatada <c>AppErrors.N11*</c> fırlatılır.
/// </summary>
public interface IN11Service
{
    // ── Sipariş ──

    /// <summary>
    /// Sipariş paketlerini tarih, durum, sipariş/paket numarası filtreleriyle sayfalı listeler.
    /// </summary>
    Task<N11OrderPage> GetOrdersAsync(Guid companyId, N11OrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişe fatura linki kaydeder; siparişte önceki link varsa yenisiyle değişir.
    /// </summary>
    Task<N11InvoiceLinkResponse> SaveInvoiceLinkAsync(Guid companyId, N11InvoiceLinkRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// n11faturam faturasının görüntüleme linkini (VKN/TCKN + UUID + belge tipi) üretir ve siparişe kaydeder.
    /// </summary>
    Task<N11InvoiceLinkResponse> SaveN11FaturamInvoiceLinkAsync(Guid companyId, N11FaturamInvoiceLinkRequest request, CancellationToken cancellationToken = default);

    // ── Ürün ──

    /// <summary>
    /// Satıcı ürünlerini (fiyat, stok, özellik, görsel) filtrelerle sayfalı listeler.
    /// </summary>
    Task<N11ProductPage> GetProductsAsync(Guid companyId, N11ProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stok kodu bazında fiyat ve/veya stok günceller; asenkron task açar.
    /// </summary>
    Task<N11ProductTaskResponse> UpdatePriceAndStockAsync(Guid companyId, N11PriceStockUpdateRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün task'ının (fiyat/stok güncellemesi) SKU bazlı sonucunu getirir.
    /// </summary>
    Task<N11TaskDetailResponse> GetTaskDetailAsync(Guid companyId, N11TaskDetailQuery query, CancellationToken cancellationToken = default);

    // ── Kategori ──

    /// <summary>
    /// n11 kategori ağacının tamamını getirir (önbellekli).
    /// </summary>
    Task<N11CategoryTree> GetCategoriesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kategori ağacında ada göre arar; eşleşmeleri tam yoluyla düz liste olarak döner.
    /// </summary>
    Task<List<N11CategoryMatch>> SearchCategoriesAsync(Guid companyId, N11CategorySearchQuery query, CancellationToken cancellationToken = default);

    // ── Müşteri soruları ──

    /// <summary>
    /// Mağazaya sorulan soruları listeler (n11 dakikada bir listelemeye izin verir).
    /// </summary>
    Task<N11QuestionListResponse> GetCustomerQuestionsAsync(Guid companyId, N11QuestionQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tek bir sorunun detayını (müşteri adı/e-postası, tarih, durum) getirir.
    /// </summary>
    Task<N11QuestionDetail> GetCustomerQuestionDetailAsync(Guid companyId, N11QuestionDetailQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Soruyu yanıtlar. Yazma işlemidir; her soru bir kez yanıtlanır ve yanıt müşteriye yayınlanır.
    /// </summary>
    Task<N11OperationResponse> AnswerCustomerQuestionAsync(Guid companyId, N11AnswerQuestionRequest request, CancellationToken cancellationToken = default);

    // ── İade ──

    /// <summary>
    /// İade taleplerini durum, işlemi yapan, arama ve tarih filtresiyle listeler (sayfa başına 20).
    /// </summary>
    Task<N11ClaimListResponse> GetClaimsAsync(Guid companyId, N11ClaimQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade ret nedenlerini getirir.
    /// </summary>
    Task<List<N11ReasonType>> GetClaimDenyReasonsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade erteleme nedenlerini getirir.
    /// </summary>
    Task<List<N11ReasonType>> GetClaimPendingReasonsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade talebini onaylar. Yazma işlemidir.
    /// </summary>
    Task<N11OperationResponse> ApproveClaimAsync(Guid companyId, N11ApproveClaimRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade talebini reddeder. Yazma işlemidir.
    /// </summary>
    Task<N11OperationResponse> DenyClaimAsync(Guid companyId, N11DenyClaimRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade talebini inceleme için erteler. Yazma işlemidir.
    /// </summary>
    Task<N11OperationResponse> PendClaimAsync(Guid companyId, N11PendClaimRequest request, CancellationToken cancellationToken = default);
}
