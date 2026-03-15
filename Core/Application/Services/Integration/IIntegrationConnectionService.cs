using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.IntegrationConnection;

namespace Application.Services
{
    public interface IIntegrationConnectionService
    {
        Task<List<IntegrationConnectionResponse>> GetAllAsync();
        Task<IntegrationConnectionResponse> GetByIdAsync(Guid id);
        Task<List<IntegrationConnectionResponse>> GetByIntegrationIdAsync(Guid integrationId);
        Task<List<IntegrationConnectionResponse>> GetByConnectionTypeIdAsync(Guid connectionTypeId);
        Task<IntegrationConnectionResponse> CreateAsync(CreateIntegrationConnectionRequest request);
        Task UpdateAsync(Guid id, UpdateIntegrationConnectionRequest request);
        Task DeleteAsync(Guid id);
    }
}
