using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Hepsiburada okuma (select) operasyonları.
/// </summary>
public interface IHepsiburadaService
{
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default);
}
