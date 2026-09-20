using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.OrderImport;

namespace Wms.Application.Services
{
    /// <summary>
    /// Şirket + extension bazlı sipariş aktarım ayarları (dbo.WmsOrderImportSettings).
    /// Aktarım ve senkron servisleri ayarı <see cref="ResolveAsync"/> ile okur; kodda sabit değer yoktur.
    /// </summary>
    public interface IWmsOrderImportSettingService
    {
        /// <summary>Mağazanın geçerli ayar setini çözer (extension satırı → şirket satırı → appsettings).</summary>
        Task<WmsResolvedOrderImportSettings> ResolveAsync(Guid companyId, string? extensionCode, CancellationToken cancellationToken = default);

        /// <summary>Şirketin ayar satırlarını sayfalayarak getirir (arama + sıralama).</summary>
        Task<PagedResult<WmsOrderImportSettingResponse>> GetPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default);

        Task<WmsOrderImportSettingResponse> GetByIdAsync(Guid id);

        Task<WmsOrderImportSettingResponse> CreateAsync(CreateWmsOrderImportSettingRequest request, Guid userId);

        Task UpdateAsync(Guid id, UpdateWmsOrderImportSettingRequest request, Guid userId);

        Task DeleteAsync(Guid id);
    }
}
