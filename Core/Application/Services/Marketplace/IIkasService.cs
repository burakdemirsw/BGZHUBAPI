using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// İkas okuma (select) operasyonları.
/// </summary>
public interface IIkasService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken = default);
}
