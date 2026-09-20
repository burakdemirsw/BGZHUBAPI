using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.InvoiceIntegrator;

namespace Extension.Application.Services.InvoiceIntegrator;

/// <summary>
/// Trendyol E-Faturam (bireysel API kullanıcısı) e-arşiv, giden e-fatura ve mükellef sorgulama operasyonları.
/// Kimlik doğrulama (signIn) ve token önbelleği servis içinde yönetilir.
/// </summary>
public interface ITrendyolEFaturamService
{
    /// <summary>
    /// VKN/TCKN'nin e-fatura mükellefi olup olmadığını ve kayıtlı etiketlerini döner. Boş liste = e-fatura mükellefi değil (e-arşiv kesilir).
    /// </summary>
    Task<List<TrendyolEFaturamTaxPayer>> GetTaxPayersAsync(Guid companyId, TrendyolEFaturamTaxPayerQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// JSON modelinden e-arşiv fatura oluşturur. Tutarlar kuruştur.
    /// </summary>
    Task<TrendyolEFaturamInvoiceResponse> CreateEArchiveAsync(Guid companyId, TrendyolEFaturamEArchiveRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// UBL XML dosyasından e-arşiv fatura oluşturur.
    /// </summary>
    Task<TrendyolEFaturamInvoiceResponse> CreateEArchiveByFileAsync(Guid companyId, TrendyolEFaturamInvoiceFile file, TrendyolEFaturamFileInfo fileInfo, CancellationToken cancellationToken = default);

    /// <summary>
    /// E-arşiv faturayı iptal eder. Geri alınamaz yazma işlemidir.
    /// </summary>
    Task<TrendyolEFaturamOperationResult> CancelEArchiveAsync(Guid companyId, TrendyolEFaturamCancelEArchiveRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// E-arşiv faturanın işlem ve GİB rapor durumunu döner.
    /// </summary>
    Task<TrendyolEFaturamInvoiceStatusResponse> GetEArchiveStatusAsync(Guid companyId, Guid invoiceUuid, CancellationToken cancellationToken = default);

    /// <summary>
    /// JSON modelinden giden e-fatura oluşturur. Tutarlar kuruştur.
    /// </summary>
    Task<TrendyolEFaturamInvoiceResponse> CreateOutgoingEInvoiceAsync(Guid companyId, TrendyolEFaturamEInvoiceRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// UBL XML dosyasından giden e-fatura oluşturur.
    /// </summary>
    Task<TrendyolEFaturamInvoiceResponse> CreateOutgoingEInvoiceByFileAsync(Guid companyId, TrendyolEFaturamInvoiceFile file, TrendyolEFaturamFileInfo fileInfo, CancellationToken cancellationToken = default);

    /// <summary>
    /// Giden e-faturanın işlem ve GİB durumunu döner.
    /// </summary>
    Task<TrendyolEFaturamInvoiceStatusResponse> GetOutgoingEInvoiceStatusAsync(Guid companyId, Guid invoiceUuid, CancellationToken cancellationToken = default);

    /// <summary>
    /// Giden e-faturaya alıcının verdiği yanıtı (kabul/red) döner.
    /// </summary>
    Task<TrendyolEFaturamSentReply> GetSentReplyAsync(Guid companyId, Guid invoiceUuid, CancellationToken cancellationToken = default);

    /// <summary>
    /// Giden e-faturayı (gerekirse yeni alıcı etiketiyle) yeniden gönderir. Yazma işlemidir.
    /// </summary>
    Task<TrendyolEFaturamOperationResult> ReSendOutgoingEInvoiceAsync(Guid companyId, TrendyolEFaturamReSendEInvoiceRequest request, CancellationToken cancellationToken = default);
}
