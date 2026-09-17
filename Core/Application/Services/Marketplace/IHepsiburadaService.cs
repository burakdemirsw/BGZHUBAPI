using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Hepsiburada sipariş, ürün ve stok operasyonları.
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
}
