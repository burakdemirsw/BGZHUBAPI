using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.RoleMenu;

namespace Application.Services
{
    /// <summary>
    /// Rol-Menü ilişkilendirme CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IRoleMenuService
    {
        Task<List<RoleMenuResponse>> GetAllAsync();
        Task<RoleMenuResponse> GetByIdAsync(Guid id);
        Task<List<RoleMenuResponse>> GetByRoleIdAsync(Guid roleId);
        Task<List<UserMenuResponse>> GetMenusByUserIdAsync(Guid userId);
        Task<bool> IsUserAuthorizedMenuAsync(Guid userId, string url);
        Task<RoleMenuResponse> CreateAsync(CreateRoleMenuRequest request);
        Task UpdateAsync(Guid id, UpdateRoleMenuRequest request);
        Task DeleteAsync(Guid id);
    }
}
