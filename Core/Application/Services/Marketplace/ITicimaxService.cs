using System;
using System.Threading;
using System.Threading.Tasks;
using TicimaxOrderService;

namespace Application.Services.Marketplace;

/// <summary>
/// Ticimax okuma (select) operasyonları.
/// </summary>
public interface ITicimaxService
{
    Task<WebSiparis?> GetOrderByOrderIdAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default);

    Task<WebSiparis?> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);
}
