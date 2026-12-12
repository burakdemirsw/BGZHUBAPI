using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// E-ticaret sitesindeki kargo firmalarının uygulamadaki kargo firmasıyla eşlemesi. Satırlar siparişlerde görülen
/// kargo firmalarından kendiliğinden açılır; panelden de eklenebilir.
/// </summary>
public interface IOrderSmsCargoMappingService
{
    /// <summary>Ayarda seçili e-ticaret sitesinin eşlemeleri ve uygulamadaki kargo firmaları.</summary>
    Task<OrderSmsCargoMappingsResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Eşlemeyi ekler (Id boşsa) ya da günceller.</summary>
    Task<OrderSmsCargoMappingResponse> SaveAsync(Guid userId, SaveOrderSmsCargoMappingRequest request, CancellationToken cancellationToken = default);

    /// <summary>Eşlemeyi siler; kargo firması sonraki siparişte görülürse satır eşlenmemiş olarak yeniden açılır.</summary>
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
