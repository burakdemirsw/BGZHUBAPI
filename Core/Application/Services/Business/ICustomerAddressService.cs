using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerAddress;

namespace Application.Services
{
    public interface ICustomerAddressService
    {
        Task<PagedResult<CustomerAddressResponse>> GetPagedAsync(PaginationRequest request);
        Task<CustomerAddressResponse> GetByIdAsync(Guid id);
        Task<List<CustomerAddressResponse>> GetByCustomerIdAsync(Guid customerId);
        Task<CustomerAddressResponse> CreateAsync(CreateCustomerAddressRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerAddressRequest request);
        Task DeleteAsync(Guid id);
    }
}
