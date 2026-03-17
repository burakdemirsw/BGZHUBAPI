using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.CustomerType;

namespace Application.Services
{
    public interface ICustomerTypeService
    {
        Task<List<CustomerTypeResponse>> GetAllAsync();
        Task<CustomerTypeResponse> GetByIdAsync(Guid id);
        Task<CustomerTypeResponse> CreateAsync(CreateCustomerTypeRequest request);
        Task UpdateAsync(Guid id, UpdateCustomerTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
