using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Customer;

namespace Application.Services
{
    /// <summary>
    /// Customer CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface ICustomerService
    {
        Task<PagedResult<CustomerDetailResponse>> GetPagedAsync(PaginationRequest request);
        Task<CustomerResponse> GetByIdAsync(Guid id);
        Task<List<CustomerResponse>> GetByUserIdAsync(Guid userId);
        Task<List<CustomerResponse>> GetBySocialMediaAccountIdAsync(Guid accountId);
        Task<PagedResult<CustomerDetailResponse>> GetByCompanyIdAsync(Guid companyId, CustomerFilterRequest filter);
        Task<List<CustomerDetailResponse>> GetTestCustomersByCompanyIdAsync(Guid companyId);
        Task<CustomerResponse> CreateAsync(CreateCustomerRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerRequest request);
        Task DeleteAsync(Guid id);
    }
}
