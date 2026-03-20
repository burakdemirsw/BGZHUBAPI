using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.RequestPriority;

namespace Application.Services
{
    /// <summary>
    /// Talep önceliği CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IRequestPriorityService
    {
        Task<PagedResult<RequestPriorityResponse>> GetPagedAsync(PaginationRequest request);
        Task<RequestPriorityResponse> GetByIdAsync(Guid id);
        Task<RequestPriorityResponse> CreateAsync(CreateRequestPriorityRequest request);
        Task UpdateAsync(Guid id, UpdateRequestPriorityRequest request);
        Task DeleteAsync(Guid id);
    }
}
