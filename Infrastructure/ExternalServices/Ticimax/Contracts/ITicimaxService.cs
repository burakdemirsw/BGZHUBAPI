using ExternalServices.Ticimax.Models;

namespace ExternalServices.Ticimax.Contracts;

/// <summary>
/// Ticimax SOAP API servis arayüzü.
/// </summary>
public interface ITicimaxService
{
    // ═══════════════════════════════════════════════════════════════════
    // ÜRÜN İŞLEMLERİ
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tüm ürünleri getirir.
    /// </summary>
    Task<List<TicimaxProduct>> GetAllProductsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirli bir ürünü ID ile getirir.
    /// </summary>
    Task<TicimaxProduct?> GetProductByIdAsync(int productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün koduna göre ürün getirir.
    /// </summary>
    Task<TicimaxProduct?> GetProductByCodeAsync(string productCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirli tarihten sonra güncellenen ürünleri getirir.
    /// </summary>
    Task<List<TicimaxProduct>> GetProductsUpdatedAfterAsync(DateTime date, CancellationToken cancellationToken = default);

    // ═══════════════════════════════════════════════════════════════════
    // SİPARİŞ İŞLEMLERİ
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tüm siparişleri getirir.
    /// </summary>
    Task<List<TicimaxOrder>> GetAllOrdersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirli bir siparişi ID ile getirir.
    /// </summary>
    Task<TicimaxOrder?> GetOrderByIdAsync(int orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş numarasına göre sipariş getirir.
    /// </summary>
    Task<TicimaxOrder?> GetOrderByNumberAsync(string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirli tarih aralığındaki siparişleri getirir.
    /// </summary>
    Task<List<TicimaxOrder>> GetOrdersByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirli durumdaki siparişleri getirir.
    /// </summary>
    Task<List<TicimaxOrder>> GetOrdersByStatusAsync(string status, CancellationToken cancellationToken = default);

    // ═══════════════════════════════════════════════════════════════════
    // KATEGORİ İŞLEMLERİ
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tüm kategorileri getirir.
    /// </summary>
    Task<List<TicimaxCategory>> GetAllCategoriesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirli bir kategoriyi ID ile getirir.
    /// </summary>
    Task<TicimaxCategory?> GetCategoryByIdAsync(int categoryId, CancellationToken cancellationToken = default);

    // ═══════════════════════════════════════════════════════════════════
    // MARKA İŞLEMLERİ
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tüm markaları getirir.
    /// </summary>
    Task<List<TicimaxBrand>> GetAllBrandsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirli bir markayı ID ile getirir.
    /// </summary>
    Task<TicimaxBrand?> GetBrandByIdAsync(int brandId, CancellationToken cancellationToken = default);

    // ═══════════════════════════════════════════════════════════════════
    // STOK İŞLEMLERİ
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürün stok bilgisini günceller.
    /// </summary>
    Task<bool> UpdateProductStockAsync(int productId, int quantity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün fiyatını günceller.
    /// </summary>
    Task<bool> UpdateProductPriceAsync(int productId, decimal price, decimal? discountedPrice = null, CancellationToken cancellationToken = default);
}
