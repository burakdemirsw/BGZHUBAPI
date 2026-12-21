using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// AI Sohbet'in Shopify araçları: sipariş detayı ve sayısı, depolar, satış özeti için siparişleri okuma; stok, fiyat ve gönderi
/// değiştirme. Okuma hataları fırlatılır (kayıt yok sanılmasın); değişiklikler kullanıcı onayından sonra çağrılır.
/// </summary>
public interface IShopifyChatService
{
    /// <summary>Sipariş numarasıyla (#1001 / 1001) ya da Shopify kimliğiyle sipariş; yoksa null.</summary>
    Task<ShopifyChatOrder?> FindOrderAsync(Guid companyId, string orderReference, CancellationToken cancellationToken = default);

    /// <summary>
    /// Filtreye uyan siparişler (en yeni önce) ve bütün listenin sayısı. Kayıtlar detayla aynı biçimdedir ama adres, fatura ve indirim
    /// ayrıntısı taşımaz; onlar için <see cref="FindOrderAsync"/>.
    /// </summary>
    Task<ShopifyChatOrderPage> ListOrdersAsync(Guid companyId, ShopifyOrderListQuery query, CancellationToken cancellationToken = default);

    /// <summary>Shopify arama söz dizimindeki filtreye uyan sipariş sayısı; sayılamazsa null.</summary>
    Task<(int Count, bool IsAtLeast)?> CountOrdersAsync(Guid companyId, string? searchQuery, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShopifyLocationResponse>> GetLocationsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dönemin (oluşturulma tarihi) bütün siparişlerini sayfa sayfa okuyup <paramref name="onPage"/>'e verir; siparişler bellekte
    /// tutulmaz. Shopify istek sınırına takılınca bekleyip yeniden dener; ilk sayfadan sonra okunamayan sayfada okunanlarla döner.
    /// </summary>
    Task<ShopifySalesScanResult> ScanSalesOrdersAsync(
        Guid companyId, DateTime startDate, DateTime endDate, Action<IReadOnlyList<ShopifySalesOrder>> onPage, CancellationToken cancellationToken = default);

    Task<List<ShopifyStockChangeResult>> ChangeVariantStocksAsync(Guid companyId, ShopifyStockChangeRequest request, CancellationToken cancellationToken = default);

    Task<List<ShopifyPriceChangeResult>> ChangeVariantPricesAsync(Guid companyId, ShopifyPriceChangeRequest request, CancellationToken cancellationToken = default);

    Task<ShopifyFulfillmentResult> FulfillOrderAsync(Guid companyId, ShopifyFulfillOrderRequest request, CancellationToken cancellationToken = default);

    Task<ShopifyFulfillmentResult> UpdateFulfillmentAsync(Guid companyId, ShopifyUpdateFulfillmentRequest request, CancellationToken cancellationToken = default);
}
