using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.User;

namespace Application.Services
{
    public interface IUserService
    {
        Task<(List<UserResponse> Items, int TotalCount)> GetAllAsync(int page, int pageSize);
        Task<UserResponse> GetByIdAsync(Guid id);
        Task<UserResponse> GetByEmailAsync(string email);
        Task<UserResponse> CreateAsync(CreateUserRequest request);
        Task UpdateAsync(Guid id, UpdateUserRequest request);
        Task DeleteAsync(Guid id);
    }
}
