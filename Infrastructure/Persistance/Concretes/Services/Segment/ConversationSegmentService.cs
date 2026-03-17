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
    public class ConversationSegmentService : IConversationSegmentService
    {
        private readonly IConversationSegmentRepository _conversationSegmentRepository;
        private readonly ISegmentRepository _segmentRepository;

        public ConversationSegmentService(
            IConversationSegmentRepository conversationSegmentRepository,
            ISegmentRepository segmentRepository)
        {
            _conversationSegmentRepository = conversationSegmentRepository;
            _segmentRepository = segmentRepository;
        }

        public async Task<List<ConversationSegmentResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _conversationSegmentRepository
                .GetWhere(cs => cs.ConversationId == conversationId, tracking: false)
                .Include(cs => cs.Segment)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<List<ConversationSegmentResponse>> GetBySegmentIdAsync(Guid segmentId)
        {
            var items = await _conversationSegmentRepository
                .GetWhere(cs => cs.SegmentId == segmentId, tracking: false)
                .Include(cs => cs.Segment)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<ConversationSegmentResponse> AddConversationToSegmentAsync(AddConversationToSegmentRequest request)
        {
            // Segment var mı kontrol et
            var segment = await _segmentRepository.GetByIdAsync(request.SegmentId);
            if (segment is null)
                throw AppErrors.SegmentNotFound;

            // Zaten ekli mi kontrol et
            var existing = await _conversationSegmentRepository
                .GetSingleAsync(cs => cs.ConversationId == request.ConversationId && cs.SegmentId == request.SegmentId, tracking: false);

            if (existing is not null)
                throw AppErrors.ConversationSegmentAlreadyExists;

            var conversationSegment = new ConversationSegment
            {
                Id = Guid.NewGuid(),
                ConversationId = request.ConversationId,
                SegmentId = request.SegmentId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _conversationSegmentRepository.AddAsync(conversationSegment);
            await _conversationSegmentRepository.SaveChangesAsync();

            // Segment bilgisiyle birlikte döndür
            conversationSegment.Segment = segment;
            return MapToResponse(conversationSegment);
        }

        public async Task AddConversationsToSegmentAsync(AddConversationsToSegmentRequest request)
        {
            // Segment var mı kontrol et
            var segment = await _segmentRepository.GetByIdAsync(request.SegmentId);
            if (segment is null)
                throw AppErrors.SegmentNotFound;

            // Mevcut ilişkileri al
            var existingConversationIds = await _conversationSegmentRepository
                .GetWhere(cs => cs.SegmentId == request.SegmentId && request.ConversationIds.Contains(cs.ConversationId), tracking: false)
                .Select(cs => cs.ConversationId)
                .ToListAsync();

            // Sadece yeni konuşmaları ekle
            var newConversationIds = request.ConversationIds.Except(existingConversationIds).ToList();

            if (newConversationIds.Count == 0)
                return;

            var newEntities = newConversationIds.Select(conversationId => new ConversationSegment
            {
                Id = Guid.NewGuid(),
                ConversationId = conversationId,
                SegmentId = request.SegmentId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            }).ToList();

            await _conversationSegmentRepository.AddRangeAsync(newEntities);
            await _conversationSegmentRepository.SaveChangesAsync();
        }

        public async Task RemoveConversationFromSegmentAsync(Guid conversationId, Guid segmentId)
        {
            var conversationSegment = await _conversationSegmentRepository
                .GetSingleAsync(cs => cs.ConversationId == conversationId && cs.SegmentId == segmentId);

            if (conversationSegment is null)
                throw AppErrors.ConversationSegmentNotFound;

            _conversationSegmentRepository.Remove(conversationSegment);
            await _conversationSegmentRepository.SaveChangesAsync();
        }

        public async Task RemoveAllConversationsFromSegmentAsync(Guid segmentId)
        {
            var conversationSegments = await _conversationSegmentRepository
                .GetWhere(cs => cs.SegmentId == segmentId)
                .ToListAsync();

            if (conversationSegments.Count > 0)
            {
                _conversationSegmentRepository.RemoveRange(conversationSegments);
                await _conversationSegmentRepository.SaveChangesAsync();
            }
        }

        public async Task RemoveAllSegmentsFromConversationAsync(Guid conversationId)
        {
            var conversationSegments = await _conversationSegmentRepository
                .GetWhere(cs => cs.ConversationId == conversationId)
                .ToListAsync();

            if (conversationSegments.Count > 0)
            {
                _conversationSegmentRepository.RemoveRange(conversationSegments);
                await _conversationSegmentRepository.SaveChangesAsync();
            }
        }

        private static ConversationSegmentResponse MapToResponse(ConversationSegment cs)
        {
            return new ConversationSegmentResponse(
                cs.Id,
                cs.ConversationId,
                cs.SegmentId,
                cs.Segment?.Name,
                cs.Segment?.ColorCode,
                cs.CreatedDate
            );
        }
    }
}
