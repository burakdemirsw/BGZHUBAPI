using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.IntegrationConnectionType;

namespace Application.Services
{
    public interface IIntegrationConnectionTypeService
    {
        Task<List<IntegrationConnectionTypeResponse>> GetAllAsync();
        Task<PagedResult<IntegrationConnectionTypeResponse>> GetPagedAsync(PaginationRequest request);
        Task<IntegrationConnectionTypeResponse> GetByIdAsync(Guid id);
        Task<IntegrationConnectionTypeResponse> GetByCodeAsync(string connectionTypeCode);
        Task<IntegrationConnectionTypeResponse> CreateAsync(CreateIntegrationConnectionTypeRequest request);
        Task UpdateAsync(Guid id, UpdateIntegrationConnectionTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
