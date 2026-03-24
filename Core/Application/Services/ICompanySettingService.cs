using System;
using System.Threading.Tasks;
using Application.DTOs.Company;

namespace Application.Services
{
    /// <summary>
    /// Şirket ayarları CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface ICompanySettingService
    {
        Task<CompanySettingResponse> GetByIdAsync(Guid id);
        Task<CompanySettingResponse> GetByCompanyIdAsync(Guid companyId);
        Task<CompanySettingResponse> CreateAsync(CreateCompanySettingRequest request);
        Task UpdateAsync(Guid id, UpdateCompanySettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
