using System;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.UserType;

namespace Application.Services
{
    public interface IUserTypeService
    {
        Task<PagedResult<UserTypeResponse>> GetPagedAsync(PaginationRequest request);
        Task<UserTypeResponse> GetByIdAsync(Guid id);
        Task<UserTypeResponse> GetByCodeAsync(string code);
        Task<UserTypeResponse> CreateAsync(CreateUserTypeRequest request);
        Task UpdateAsync(Guid id, UpdateUserTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
