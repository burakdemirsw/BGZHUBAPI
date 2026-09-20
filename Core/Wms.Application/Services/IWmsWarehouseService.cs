using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Wms.Application.DTOs.Warehouse;

namespace Wms.Application.Services
{
    /// <summary>Depo tanımları (dbo.WmsWarehouses).</summary>
    public interface IWmsWarehouseService
    {
        Task<List<WarehouseResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<WarehouseResponse> GetByIdAsync(Guid id);
        Task<WarehouseResponse> GetByCodeAsync(Guid companyId, string warehouseCode);
        Task<WarehouseResponse> CreateAsync(CreateWarehouseRequest request, Guid? userId);
        Task UpdateAsync(Guid id, UpdateWarehouseRequest request, Guid? userId);
        Task DeleteAsync(Guid id);
    }
}
