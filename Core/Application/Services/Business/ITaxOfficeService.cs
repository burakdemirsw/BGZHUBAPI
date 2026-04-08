using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.TaxOffice;

namespace Application.Services
{
    public interface ITaxOfficeService
    {
        Task<PagedResult<TaxOfficeResponse>> GetPagedAsync(PaginationRequest request);
        Task<TaxOfficeResponse> GetByIdAsync(Guid id);
        Task<TaxOfficeResponse> CreateAsync(CreateTaxOfficeRequest request);
        Task UpdateAsync(Guid id, UpdateTaxOfficeRequest request);
        Task DeleteAsync(Guid id);
    }
}
