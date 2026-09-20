using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Segment;
using Application.Repositories;
using Ai.Application.Repositories;
using Application.Services;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class SegmentService : ISegmentService
    {
        private readonly ISegmentRepository _segmentRepository;
        private readonly IConversationSegmentRepository _conversationSegmentRepository;

        public SegmentService(
            ISegmentRepository segmentRepository,
            IConversationSegmentRepository conversationSegmentRepository)
        {
            _segmentRepository = segmentRepository;
            _conversationSegmentRepository = conversationSegmentRepository;
        }

        public async Task<PagedResult<SegmentResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _segmentRepository
                .GetWhere(s => s.CompanyId == request.CompanyId, tracking: false);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(s => s.Name.ToLower().Contains(searchTerm) ||
                    (s.Description != null && s.Description.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(s => s.Name) : query.OrderBy(s => s.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(s => s.CreatedDate) : query.OrderBy(s => s.CreatedDate),
                _ => query.OrderBy(s => s.Name)
            };

            var segmentIds = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(s => s.Id)
                .ToListAsync();

            var conversationCounts = await _conversationSegmentRepository
                .GetWhere(cs => segmentIds.Contains(cs.SegmentId), tracking: false)
                .GroupBy(cs => cs.SegmentId)
                .Select(g => new { SegmentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SegmentId, x => x.Count);

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            var result = items.Select(item =>
                MapToResponse(item, conversationCounts.GetValueOrDefault(item.Id, 0)))
                .ToList();

            return PagedResult<SegmentResponse>.Create(result, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<SegmentResponse> GetByIdAsync(Guid id)
        {
            var segment = await _segmentRepository.GetByIdAsync(id);
            if (segment is null)
                throw AppErrors.SegmentNotFound;

            var conversationCount = await _conversationSegmentRepository
                .GetWhere(cs => cs.SegmentId == id, tracking: false)
                .CountAsync();

            return MapToResponse(segment, conversationCount);
        }

        public async Task<List<SegmentResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _segmentRepository
                .GetWhere(s => s.UserId == userId, tracking: false)
                .ToListAsync();

            var result = new List<SegmentResponse>();
            foreach (var item in items)
            {
                var conversationCount = await _conversationSegmentRepository
                    .GetWhere(cs => cs.SegmentId == item.Id, tracking: false)
                    .CountAsync();
                result.Add(MapToResponse(item, conversationCount));
            }

            return result;
        }

        public async Task<SegmentResponse> CreateAsync(CreateSegmentRequest request)
        {
            // Aynı şirket için aynı isimde segment var mı kontrol et
            var existing = await _segmentRepository
                .GetSingleAsync(s => s.CompanyId == request.CompanyId && s.Name == request.Name, tracking: false);

            if (existing is not null)
                throw AppErrors.SegmentAlreadyExists;

            var segment = new Segment
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                Name = request.Name,
                Description = request.Description,
                ColorCode = request.ColorCode,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _segmentRepository.AddAsync(segment);
            await _segmentRepository.SaveChangesAsync();

            return MapToResponse(segment, 0);
        }

        public async Task UpdateAsync(Guid id, UpdateSegmentRequest request)
        {
            var segment = await _segmentRepository.GetByIdAsync(id);
            if (segment is null)
                throw AppErrors.SegmentNotFound;

            // Aynı şirket için aynı isimde başka segment var mı kontrol et
            var existing = await _segmentRepository
                .GetSingleAsync(s => s.CompanyId == segment.CompanyId && s.Name == request.Name && s.Id != id, tracking: false);

            if (existing is not null)
                throw AppErrors.SegmentAlreadyExists;

            segment.Name = request.Name;
            segment.Description = request.Description;
            segment.ColorCode = request.ColorCode;
            segment.IsBlocked = request.IsBlocked;
            segment.UpdatedDate = DateTime.Now;

            _segmentRepository.Update(segment);
            await _segmentRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var segment = await _segmentRepository.GetByIdAsync(id);
            if (segment is null)
                throw AppErrors.SegmentNotFound;

            // Önce ilişkili ConversationSegment kayıtlarını sil
            var conversationSegments = await _conversationSegmentRepository
                .GetWhere(cs => cs.SegmentId == id)
                .ToListAsync();

            if (conversationSegments.Count > 0)
            {
                _conversationSegmentRepository.RemoveRange(conversationSegments);
            }

            _segmentRepository.Remove(segment);
            await _segmentRepository.SaveChangesAsync();
        }

        private static SegmentResponse MapToResponse(Segment segment, int conversationCount)
        {
            return new SegmentResponse(
                segment.Id,
                segment.UserId,
                segment.CompanyId,
                segment.Name,
                segment.Description,
                segment.ColorCode,
                segment.IsBlocked,
                segment.CreatedDate,
                segment.UpdatedDate,
                conversationCount
            );
        }

        public async Task<List<SegmentResponse>> GetByCompanyIdAsync(Guid companyId)
        {
            var items = await _segmentRepository
                .GetWhere(s => s.CompanyId == companyId, tracking: false)
                .ToListAsync();

            var result = new List<SegmentResponse>();
            foreach (var item in items)
            {
                var conversationCount = await _conversationSegmentRepository
                    .GetWhere(cs => cs.SegmentId == item.Id, tracking: false)
                    .CountAsync();
                result.Add(MapToResponse(item, conversationCount));
            }

            return result;
        }
    }
}
