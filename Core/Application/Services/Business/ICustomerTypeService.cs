using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerType;

namespace Application.Services
{
    public interface ICustomerTypeService
    {
        Task<PagedResult<CustomerTypeResponse>> GetPagedAsync(PaginationRequest request);
        Task<CustomerTypeResponse> GetByIdAsync(Guid id);
        Task<CustomerTypeResponse> CreateAsync(CreateCustomerTypeRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
