using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Segment;

namespace Application.Services
{
    /// <summary>
    /// Segment CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface ISegmentService
    {
        Task<List<SegmentResponse>> GetAllAsync();
        Task<SegmentResponse> GetByIdAsync(Guid id);
        Task<List<SegmentResponse>> GetByUserIdAsync(Guid userId);
        Task<SegmentResponse> CreateAsync(CreateSegmentRequest request);
        Task UpdateAsync(Guid id, UpdateSegmentRequest request);
        Task DeleteAsync(Guid id);
    }
}
