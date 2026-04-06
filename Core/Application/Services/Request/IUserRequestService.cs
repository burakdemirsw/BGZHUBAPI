using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.UserRequest;
using Application.DTOs.UserRequestMessage;

namespace Application.Services
{
    /// <summary>
    /// Kullanıcı talebi CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IUserRequestService
    {
        Task<PagedResult<UserRequestResponse>> GetPagedAsync(PaginationRequest request);
        Task<PagedResult<UserRequestResponse>> GetAllPagedAsync(AdminPaginationRequest request);
        Task<UserRequestResponse> GetByIdAsync(Guid id);
        Task<List<UserRequestResponse>> GetByUserIdAsync(Guid userId);
        Task<List<UserRequestResponse>> GetByAssignedUserIdAsync(Guid assignedUserId);
        Task<List<UserRequestResponse>> GetByStatusIdAsync(Guid statusId);
        Task<UserRequestResponse> CreateAsync(CreateUserRequestRequest request);
        Task UpdateAsync(Guid id, UpdateUserRequestRequest request);
        Task CloseRequestAsync(Guid id);
        Task DeleteAsync(Guid id);

        // UserRequestMessage işlemleri
        Task<List<UserRequestMessageResponse>> GetMessagesByRequestIdAsync(Guid requestId);
        Task<UserRequestMessageResponse> AddMessageAsync(CreateUserRequestMessageRequest request);
    }
}
