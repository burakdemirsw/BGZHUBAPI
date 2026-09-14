using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Ideasoft okuma (select) operasyonları.
/// </summary>
public interface IIdeasoftService
{
    /// <summary>
    /// Ideasoft siparişlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IdeasoftOrderQuery query, CancellationToken cancellationToken = default);
}
