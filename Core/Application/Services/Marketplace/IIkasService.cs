using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// İkas okuma (select) operasyonları.
/// </summary>
public interface IIkasService
{
    /// <summary>
    /// Order number bazlı tek siparişi getirir.
    /// </summary>
    Task<List<IkasOrder>> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);
}
