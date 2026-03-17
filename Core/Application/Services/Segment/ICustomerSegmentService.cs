using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Segment;

namespace Application.Services
{
    /// <summary>
    /// CustomerSegment işlemleri için servis arayüzü.
    /// </summary>
    public interface ICustomerSegmentService
    {
        Task<List<CustomerSegmentResponse>> GetByCustomerIdAsync(Guid customerId);
        Task<List<CustomerSegmentResponse>> GetBySegmentIdAsync(Guid segmentId);
        Task<CustomerSegmentResponse> AddCustomerToSegmentAsync(AddCustomerToSegmentRequest request);
        Task AddCustomersToSegmentAsync(AddCustomersToSegmentRequest request);
        Task RemoveCustomerFromSegmentAsync(Guid customerId, Guid segmentId);
        Task RemoveAllCustomersFromSegmentAsync(Guid segmentId);
        Task RemoveAllSegmentsFromCustomerAsync(Guid customerId);
    }
}
