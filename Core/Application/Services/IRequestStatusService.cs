using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.RequestStatus;

namespace Application.Services
{
    /// <summary>
    /// Talep durumu CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IRequestStatusService
    {
        Task<List<RequestStatusResponse>> GetAllAsync();
        Task<RequestStatusResponse> GetByIdAsync(Guid id);
        Task<RequestStatusResponse> CreateAsync(CreateRequestStatusRequest request);
        Task UpdateAsync(Guid id, UpdateRequestStatusRequest request);
        Task DeleteAsync(Guid id);
    }
}
