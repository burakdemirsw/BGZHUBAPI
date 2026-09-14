using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Shopify okuma (select) operasyonları.
/// </summary>
public interface IShopifyService
{
    /// <summary>
    /// Shopify siparişlerini filtre parametreleri ile çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, ShopifyOrderQuery query, CancellationToken cancellationToken = default);
}
