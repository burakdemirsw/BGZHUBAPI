using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Hepsiburada sipariş, ürün, stok ve Satıcıya Sor (müşteri sorusu) operasyonları.
/// </summary>
public interface IHepsiburadaService
{
    /// <summary>
    /// Hepsiburada siparişlerini sipariş numarası veya paket numarasına göre çeker.
    /// </summary>
    Task<HepsiburadaOrderListResponse?> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hepsiburada OMS siparişlerini tarih aralığı ve offset/limit ile listeler.
    /// </summary>
    Task<HepsiburadaOrderPageResponse?> GetOrderListAsync(Guid companyId, HepsiburadaOrderListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hepsiburada katalog ürünlerini barkod / satıcı SKU / Hepsiburada SKU filtresiyle listeler.
    /// </summary>
    Task<HepsiburadaCatalogProductResponse?> GetProductsAsync(Guid companyId, HepsiburadaProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkoda ait katalog ürünlerini çeker.
    /// </summary>
    Task<IReadOnlyList<HepsiburadaCatalogProduct>> GetProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün koduna (satıcı SKU veya "HB" ile başlayan Hepsiburada SKU) ait katalog ürünlerini çeker.
    /// </summary>
    Task<IReadOnlyList<HepsiburadaCatalogProduct>> GetProductsByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tarih aralığında sipariş alan ürünlerin katalog bilgisini sayfalı çeker (katalog API'sinde tarih filtresi yoktur).
    /// </summary>
    Task<HepsiburadaProductDateRangeResponse> GetProductsByDateRangeAsync(Guid companyId, HepsiburadaProductDateRangeQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hepsiburada listing'lerini (stok, fiyat, satış durumu) SKU listeleriyle çeker.
    /// </summary>
    Task<HepsiburadaListingResponse?> GetListingsAsync(Guid companyId, HepsiburadaListingQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya ürün kodu ile ürünün stok ve fiyat bilgisini çeker.
    /// </summary>
    Task<HepsiburadaProductStockResponse> GetProductStockAsync(Guid companyId, HepsiburadaProductStockQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya satıcı SKU bazlı stok güncellemesini Hepsiburada'ya gönderir; sonuç dönen Id ile asenkron sorgulanır.
    /// </summary>
    Task<HepsiburadaUploadResponse?> UpdateStockAsync(Guid companyId, HepsiburadaStockUpdateRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stok güncellemesinin işlenme sonucunu çeker.
    /// </summary>
    Task<HepsiburadaUploadResultResponse?> GetStockUploadResultAsync(Guid companyId, string uploadId, CancellationToken cancellationToken = default);

    /// <summary>
    /// OMS siparişlerini 24 saatlik pencerelerle tarayıp müşteri ID, e-posta, ad veya telefon ile eşleşen müşteri profillerini türetir.
    /// </summary>
    Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, HepsiburadaCustomerQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Satıcıya sorulan müşteri sorularını durum, kaynak, tarih ve arama metnine göre listeler.
    /// </summary>
    Task<MarketplaceToolResult> GetCustomerQuestionsAsync(Guid companyId, HepsiburadaQuestionQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cevap bekleyen bir müşteri sorusunu cevaplar (yazma işlemi; cevap müşteriye yayınlanır).
    /// </summary>
    Task<MarketplaceToolResult> AnswerCustomerQuestionAsync(Guid companyId, HepsiburadaAnswerQuestionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Satıcıya sorulan soruların durum bazlı sayılarını çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetCustomerQuestionCountsAsync(Guid companyId, CancellationToken cancellationToken = default);
}
