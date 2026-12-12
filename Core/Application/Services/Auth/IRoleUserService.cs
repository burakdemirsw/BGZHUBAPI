using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;

namespace Application.Services
{
    /// <summary>
    /// Rol-Kullanıcı ilişkilendirme CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IRoleUserService
    {
        Task<List<RoleUserResponse>> GetAllAsync();
        Task<RoleUserResponse> GetByIdAsync(Guid id);
        Task<List<RoleUserResponse>> GetByRoleIdAsync(Guid roleId);
        Task<List<RoleUserResponse>> GetByUserIdAsync(Guid userId);
        Task<RoleUserResponse> CreateAsync(CreateRoleUserRequest request);
        Task<BulkRoleUserResponse> CreateBulkAsync(CreateBulkRoleUserRequest request);
        Task UpdateAsync(Guid id, UpdateRoleUserRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Kullanıcının adı verilen role (<c>RoleDescription</c>, ör. <see cref="Application.DTOs.RoleUser.RoleNames.SystemAdmin"/>) atanıp atanmadığını döner.
        /// </summary>
        Task<bool> IsInRoleAsync(Guid userId, string roleDescription, CancellationToken cancellationToken = default);
    }
}
