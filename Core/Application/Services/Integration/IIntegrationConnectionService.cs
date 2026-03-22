using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.IntegrationConnection;

namespace Application.Services
{
    public interface IIntegrationConnectionService
    {
        Task<List<IntegrationConnectionResponse>> GetAllAsync();
        Task<PagedResult<IntegrationConnectionResponse>> GetPagedAsync(PaginationRequest request);
        Task<IntegrationConnectionResponse> GetByIdAsync(Guid id);
        Task<List<IntegrationConnectionResponse>> GetByIntegrationUserIdAsync(Guid integrationUserId);
        Task<List<IntegrationConnectionResponse>> GetByConnectionTypeIdAsync(Guid connectionTypeId);
        Task<List<IntegrationConnectionResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<IntegrationConnectionResponse> CreateAsync(CreateIntegrationConnectionRequest request);
        Task UpdateAsync(Guid id, UpdateIntegrationConnectionRequest request);
        Task DeleteAsync(Guid id);
    }
}
