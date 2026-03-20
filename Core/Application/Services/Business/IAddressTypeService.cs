using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.AddressType;

namespace Application.Services
{
    public interface IAddressTypeService
    {
        Task<PagedResult<AddressTypeResponse>> GetPagedAsync(PaginationRequest request);
        Task<AddressTypeResponse> GetByIdAsync(Guid id);
        Task<AddressTypeResponse> CreateAsync(CreateAddressTypeRequest request);
        Task UpdateAsync(Guid id, UpdateAddressTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
