using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerDescription;

namespace Application.Services
{
    public interface ICustomerDescriptionService
    {
        Task<PagedResult<CustomerDescriptionResponse>> GetPagedAsync(PaginationRequest request);
        Task<CustomerDescriptionResponse> GetByIdAsync(Guid id);
        Task<List<CustomerDescriptionResponse>> GetByCustomerIdAsync(Guid customerId);
        Task<CustomerDescriptionResponse> CreateAsync(CreateCustomerDescriptionRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerDescriptionRequest request);
        Task DeleteAsync(Guid id);
    }
}