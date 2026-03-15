using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.UserCompany;

namespace Application.Services
{
    /// <summary>
    /// UserCompany CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IUserCompanyService
    {
        Task<List<UserCompanyResponse>> GetAllAsync();
        Task<UserCompanyResponse> GetByIdAsync(Guid id);
        Task<List<UserCompanyResponse>> GetByUserIdAsync(Guid userId);
        Task<UserCompanyResponse> CreateAsync(CreateUserCompanyRequest request);
        Task UpdateAsync(Guid id, UpdateUserCompanyRequest request);
        Task DeleteAsync(Guid id);
    }
}
