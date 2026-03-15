using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.IntegrationType;

namespace Application.Services
{
    public interface IIntegrationTypeService
    {
        Task<List<IntegrationTypeResponse>> GetAllAsync();
        Task<IntegrationTypeResponse> GetByIdAsync(Guid id);
        Task<IntegrationTypeResponse> GetByCodeAsync(string integrationTypeCode);
        Task<IntegrationTypeResponse> CreateAsync(CreateIntegrationTypeRequest request);
        Task UpdateAsync(Guid id, UpdateIntegrationTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
