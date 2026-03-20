using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerContact;

namespace Application.Services
{
    public interface ICustomerContactService
    {
        Task<PagedResult<CustomerContactResponse>> GetPagedAsync(PaginationRequest request);
        Task<CustomerContactResponse> GetByIdAsync(Guid id);
        Task<List<CustomerContactResponse>> GetByCustomerIdAsync(Guid customerId);
        Task<CustomerContactResponse> CreateAsync(CreateCustomerContactRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerContactRequest request);
        Task DeleteAsync(Guid id);
    }
}
