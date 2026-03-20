using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Segment;

namespace Application.Services
{
    /// <summary>
    /// Segment CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface ISegmentService
    {
        Task<PagedResult<SegmentResponse>> GetPagedAsync(PaginationRequest request);
        Task<SegmentResponse> GetByIdAsync(Guid id);
        Task<List<SegmentResponse>> GetByUserIdAsync(Guid userId);
        Task<List<SegmentResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<SegmentResponse> CreateAsync(CreateSegmentRequest request);
        Task UpdateAsync(Guid id, UpdateSegmentRequest request);
        Task DeleteAsync(Guid id);
    }
}
