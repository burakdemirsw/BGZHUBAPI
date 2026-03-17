using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.CustomerContact;

namespace Application.Services
{
    public interface ICustomerContactService
    {
        Task<List<CustomerContactResponse>> GetAllAsync();
        Task<CustomerContactResponse> GetByIdAsync(Guid id);
        Task<List<CustomerContactResponse>> GetByCustomerIdAsync(Guid customerId);
        Task<CustomerContactResponse> CreateAsync(CreateCustomerContactRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerContactRequest request);
        Task DeleteAsync(Guid id);
    }
}
