using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Çiçeksepeti ürün, stok-fiyat, sipariş, fatura, iade ve ürün sorusu operasyonları.
/// </summary>
public interface ICicekSepetiService
{
    /// <summary>
    /// Satıcının Çiçeksepeti'ndeki ürünlerini durum, stok kodu ve varyant adı filtresiyle sayfalı listeler.
    /// </summary>
    Task<CicekSepetiProductListResponse> GetProductsAsync(Guid companyId, CicekSepetiProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünlerin stok ve fiyatını tedarikçi varyant koduyla günceller. İstek kuyruğa alınır; sonuç batchId ile izlenir.
    /// </summary>
    Task<CicekSepetiBatchResponse> UpdatePriceAndStockAsync(Guid companyId, CicekSepetiUpdatePriceAndStockRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün yükleme, güncelleme ve stok-fiyat işlemlerinin kalem bazlı sonucunu getirir.
    /// </summary>
    Task<CicekSepetiBatchStatusResponse> GetBatchStatusAsync(Guid companyId, string batchId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişleri (alt sipariş bazında) tarih aralığı, durum veya sipariş numarasına göre listeler.
    /// </summary>
    Task<CicekSepetiOrderResponse> GetOrdersAsync(Guid companyId, CicekSepetiOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Alt siparişlerin faturasını (base64 PDF veya PDF linki) gönderir; Çiçeksepeti müşteriye mail atar.
    /// </summary>
    Task<CicekSepetiRawResponse> SendInvoiceAsync(Guid companyId, CicekSepetiSendInvoiceRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade veya değişim talebi gelmiş siparişleri listeler.
    /// </summary>
    Task<CicekSepetiClaimResponse> GetClaimsAsync(Guid companyId, CicekSepetiClaimQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Entegrasyon dışı kargoyla gelen iadenin tedarikçiye ulaştığını bildirir; sipariş "İade Tedarikçide" durumuna geçer.
    /// </summary>
    Task<CicekSepetiRefundReceivedResponse> MarkRefundReceivedAsync(Guid companyId, CicekSepetiRefundReceivedRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sorularını tarih aralığı, ürün kodu, cevap ve yayın durumuna göre listeler.
    /// </summary>
    Task<CicekSepetiQuestionResponse> GetCustomerQuestionsAsync(Guid companyId, CicekSepetiQuestionQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sorusuna işlem uygular (cevapla ve yayınla, yalnızca müşteriye cevapla, uygunsuz içerik bildir, başka satıcıya ait).
    /// Yazma işlemidir.
    /// </summary>
    Task<CicekSepetiRawResponse> AnswerCustomerQuestionAsync(Guid companyId, CicekSepetiAnswerQuestionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Soru cevaplamada kullanılabilecek işlem türlerini (BranchActionId) ve alt türlerini (BranchActionDetailId) getirir.
    /// </summary>
    Task<CicekSepetiRawResponse> GetQuestionActionsAsync(Guid companyId, CancellationToken cancellationToken = default);
}
