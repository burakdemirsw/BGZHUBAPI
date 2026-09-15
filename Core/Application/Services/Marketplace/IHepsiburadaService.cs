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

    /// <summary>
    /// Hepsiburada siparişlerini tarih aralığına göre çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int offset = 0, int limit = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hepsiburada'da sipariş numarasına göre sipariş çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);
}
