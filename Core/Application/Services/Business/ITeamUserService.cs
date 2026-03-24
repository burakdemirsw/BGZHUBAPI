using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.TeamUser;

namespace Application.Services
{
    /// <summary>
    /// TeamUser CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface ITeamUserService
    {
        Task<PagedResult<TeamUserResponse>> GetPagedAsync(PaginationRequest request);
        Task<TeamUserResponse> GetByIdAsync(Guid id);
        Task<List<TeamUserResponse>> GetByTeamIdAsync(Guid teamId);
        Task<List<TeamUserResponse>> GetByUserIdAsync(Guid userId);
        Task<TeamUserResponse> CreateAsync(CreateTeamUserRequest request);
        Task UpdateAsync(Guid id, UpdateTeamUserRequest request);
        Task DeleteAsync(Guid id);
    }
}
