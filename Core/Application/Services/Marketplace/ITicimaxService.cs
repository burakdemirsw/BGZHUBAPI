using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Ticimax okuma (select) operasyonları.
/// </summary>
public interface ITicimaxService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);

    Task<MarketplaceToolResult> GetOrderAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);

    Task<MarketplaceToolResult> UpdateOrderStatusAsync(Guid companyId, TicimaxOrderStatusUpdateQuery query, CancellationToken cancellationToken = default);
}
