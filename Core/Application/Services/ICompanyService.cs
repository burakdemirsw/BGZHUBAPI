using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Company;

namespace Application.Services
{
    public interface ICompanyService
    {
        Task<PagedResult<CompanyResponse>> GetPagedAsync(PaginationRequest request);
        Task<CompanyResponse> GetByIdAsync(Guid id);
        Task<CompanyResponse> GetByTaxNumberAsync(string taxNumber);
        Task<CompanyResponse> CreateAsync(CreateCompanyRequest request);
        Task UpdateAsync(Guid id, UpdateCompanyRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>Kullanıcısı olan her şirketin kullanıcı sayısı (kullanıcısı olmayan şirket listede yer almaz).</summary>
        Task<List<CompanyUserCountResponse>> GetUserCountsAsync();
    }
}
