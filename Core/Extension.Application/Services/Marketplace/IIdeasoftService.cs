using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Ideasoft okuma (select) operasyonları.
/// </summary>
public interface IIdeasoftService
{
    /// <summary>
    /// Ideasoft siparişlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IdeasoftOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ideasoft müşterilerini ID ile tekil veya e-posta/telefon/arama filtreleriyle sayfalı çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetCustomersAsync(Guid companyId, IdeasoftCustomerQuery query, CancellationToken cancellationToken = default);
}
