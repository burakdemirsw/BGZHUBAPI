using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.AddressType;

namespace Application.Services
{
    public interface IAddressTypeService
    {
        Task<List<AddressTypeResponse>> GetAllAsync();
        Task<AddressTypeResponse> GetByIdAsync(Guid id);
        Task<AddressTypeResponse> CreateAsync(CreateAddressTypeRequest request);
        Task UpdateAsync(Guid id, UpdateAddressTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
