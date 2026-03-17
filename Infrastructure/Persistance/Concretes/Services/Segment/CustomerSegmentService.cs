using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Segment;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class CustomerSegmentService : ICustomerSegmentService
    {
        private readonly ICustomerSegmentRepository _customerSegmentRepository;
        private readonly ISegmentRepository _segmentRepository;

        public CustomerSegmentService(
            ICustomerSegmentRepository customerSegmentRepository,
            ISegmentRepository segmentRepository)
        {
            _customerSegmentRepository = customerSegmentRepository;
            _segmentRepository = segmentRepository;
        }

        public async Task<List<CustomerSegmentResponse>> GetByCustomerIdAsync(Guid customerId)
        {
            var items = await _customerSegmentRepository
                .GetWhere(cs => cs.CustomerId == customerId, tracking: false)
                .Include(cs => cs.Segment)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<List<CustomerSegmentResponse>> GetBySegmentIdAsync(Guid segmentId)
        {
            var items = await _customerSegmentRepository
                .GetWhere(cs => cs.SegmentId == segmentId, tracking: false)
                .Include(cs => cs.Segment)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<CustomerSegmentResponse> AddCustomerToSegmentAsync(AddCustomerToSegmentRequest request)
        {
            // Segment var mı kontrol et
            var segment = await _segmentRepository.GetByIdAsync(request.SegmentId);
            if (segment is null)
                throw AppErrors.SegmentNotFound;

            // Zaten ekli mi kontrol et
            var existing = await _customerSegmentRepository
                .GetSingleAsync(cs => cs.CustomerId == request.CustomerId && cs.SegmentId == request.SegmentId, tracking: false);

            if (existing is not null)
                throw AppErrors.CustomerSegmentAlreadyExists;

            var customerSegment = new CustomerSegment
            {
                Id = Guid.NewGuid(),
                CustomerId = request.CustomerId,
                SegmentId = request.SegmentId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _customerSegmentRepository.AddAsync(customerSegment);
            await _customerSegmentRepository.SaveChangesAsync();

            // Segment bilgisiyle birlikte döndür
            customerSegment.Segment = segment;
            return MapToResponse(customerSegment);
        }

        public async Task AddCustomersToSegmentAsync(AddCustomersToSegmentRequest request)
        {
            // Segment var mı kontrol et
            var segment = await _segmentRepository.GetByIdAsync(request.SegmentId);
            if (segment is null)
                throw AppErrors.SegmentNotFound;

            // Mevcut ilişkileri al
            var existingCustomerIds = await _customerSegmentRepository
                .GetWhere(cs => cs.SegmentId == request.SegmentId && request.CustomerIds.Contains(cs.CustomerId), tracking: false)
                .Select(cs => cs.CustomerId)
                .ToListAsync();

            // Sadece yeni müşterileri ekle
            var newCustomerIds = request.CustomerIds.Except(existingCustomerIds).ToList();

            if (newCustomerIds.Count == 0)
                return;

            var newEntities = newCustomerIds.Select(customerId => new CustomerSegment
            {
                Id = Guid.NewGuid(),
                CustomerId = customerId,
                SegmentId = request.SegmentId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            }).ToList();

            await _customerSegmentRepository.AddRangeAsync(newEntities);
            await _customerSegmentRepository.SaveChangesAsync();
        }

        public async Task RemoveCustomerFromSegmentAsync(Guid customerId, Guid segmentId)
        {
            var customerSegment = await _customerSegmentRepository
                .GetSingleAsync(cs => cs.CustomerId == customerId && cs.SegmentId == segmentId);

            if (customerSegment is null)
                throw AppErrors.CustomerSegmentNotFound;

            _customerSegmentRepository.Remove(customerSegment);
            await _customerSegmentRepository.SaveChangesAsync();
        }

        public async Task RemoveAllCustomersFromSegmentAsync(Guid segmentId)
        {
            var customerSegments = await _customerSegmentRepository
                .GetWhere(cs => cs.SegmentId == segmentId)
                .ToListAsync();

            if (customerSegments.Count > 0)
            {
                _customerSegmentRepository.RemoveRange(customerSegments);
                await _customerSegmentRepository.SaveChangesAsync();
            }
        }

        public async Task RemoveAllSegmentsFromCustomerAsync(Guid customerId)
        {
            var customerSegments = await _customerSegmentRepository
                .GetWhere(cs => cs.CustomerId == customerId)
                .ToListAsync();

            if (customerSegments.Count > 0)
            {
                _customerSegmentRepository.RemoveRange(customerSegments);
                await _customerSegmentRepository.SaveChangesAsync();
            }
        }

        private static CustomerSegmentResponse MapToResponse(CustomerSegment cs)
        {
            return new CustomerSegmentResponse(
                cs.Id,
                cs.CustomerId,
                cs.SegmentId,
                cs.Segment?.Name,
                cs.Segment?.ColorCode,
                cs.CreatedDate
            );
        }
    }
}
