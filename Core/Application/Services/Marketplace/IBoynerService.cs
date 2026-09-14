using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Boyner okuma (select) operasyonları.
/// </summary>
public interface IBoynerService
{
    /// <summary>
    /// Boyner siparişlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, BoynerOrderQuery query, CancellationToken cancellationToken = default);
}
