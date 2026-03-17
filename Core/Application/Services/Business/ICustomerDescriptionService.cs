using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.CustomerDescription;

namespace Application.Services
{
    public interface ICustomerDescriptionService
    {
        Task<List<CustomerDescriptionResponse>> GetAllAsync();
        Task<CustomerDescriptionResponse> GetByIdAsync(Guid id);
        Task<List<CustomerDescriptionResponse>> GetByCustomerIdAsync(Guid customerId);
        Task<CustomerDescriptionResponse> CreateAsync(CreateCustomerDescriptionRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerDescriptionRequest request);
        Task DeleteAsync(Guid id);
    }
}