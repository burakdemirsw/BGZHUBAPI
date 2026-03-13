using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Role;

namespace Application.Services
{
    /// <summary>
    /// Rol CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IRoleService
    {
        Task<List<RoleResponse>> GetAllAsync();
        Task<RoleResponse> GetByIdAsync(Guid id);
        Task<RoleResponse> CreateAsync(CreateRoleRequest request);
        Task UpdateAsync(Guid id, UpdateRoleRequest request);
        Task DeleteAsync(Guid id);
    }
}
