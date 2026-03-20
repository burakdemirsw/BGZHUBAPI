using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.IntegrationCustomer;

namespace Application.Services;

public interface IIntegrationCustomerService
{
    Task<PagedResult<IntegrationCustomerResponse>> GetAllAsync(IntegrationCustomerFilterRequest filter);
    Task<IntegrationCustomerResponse> GetByIdAsync(Guid id);
    Task<List<IntegrationCustomerResponse>> GetByIntegrationUserIdAsync(Guid integrationUserId);
    Task<List<IntegrationCustomerResponse>> GetByCustomerIdAsync(Guid customerId);
    Task<List<IntegrationCustomerResponse>> GetByCompanyIdAsync(Guid companyId);
    Task<IntegrationCustomerResponse?> GetByIntegrationUserAndCustomerAsync(Guid integrationUserId, Guid customerId);
    Task<IntegrationCustomerResponse> CreateAsync(CreateIntegrationCustomerRequest request);
    Task<List<IntegrationCustomerResponse>> BulkCreateAsync(BulkCreateIntegrationCustomerRequest request);
    Task UpdateAsync(Guid id, UpdateIntegrationCustomerRequest request);
    Task DeleteAsync(Guid id);
    Task DeleteByIntegrationUserAndCustomerAsync(Guid integrationUserId, Guid customerId);
}
