using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.RequestPriority;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RequestPriorityService : IRequestPriorityService
    {
        private readonly IRequestPriorityRepository _requestPriorityRepository;

        public RequestPriorityService(IRequestPriorityRepository requestPriorityRepository)
        {
            _requestPriorityRepository = requestPriorityRepository;
        }

        public async Task<PagedResult<RequestPriorityResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _requestPriorityRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(p => p.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(p => p.CreatedDate) : query.OrderBy(p => p.CreatedDate),
                _ => query.OrderBy(p => p.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(p => MapToResponse(p))
                .ToListAsync();

            return PagedResult<RequestPriorityResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<RequestPriorityResponse> GetByIdAsync(Guid id)
        {
            var priority = await _requestPriorityRepository.GetByIdAsync(id);
            if (priority is null)
                throw AppErrors.RequestPriorityNotFound;

            return MapToResponse(priority);
        }

        public async Task<RequestPriorityResponse> CreateAsync(CreateRequestPriorityRequest request)
        {
            if (request.IsDefault)
                await ClearExistingDefaultAsync();

            var priority = new RequestPriority
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                IsDefault = request.IsDefault,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _requestPriorityRepository.AddAsync(priority);
            await _requestPriorityRepository.SaveChangesAsync();

            return MapToResponse(priority);
        }

        public async Task UpdateAsync(Guid id, UpdateRequestPriorityRequest request)
        {
            var priority = await _requestPriorityRepository.GetByIdAsync(id);
            if (priority is null)
                throw AppErrors.RequestPriorityNotFound;

            if (request.IsDefault)
                await ClearExistingDefaultAsync(id);

            priority.Name = request.Name;
            priority.Description = request.Description;
            priority.IsDefault = request.IsDefault;
            priority.IsBlocked = request.IsBlocked;
            priority.UpdatedDate = DateTime.Now;

            _requestPriorityRepository.Update(priority);
            await _requestPriorityRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var priority = await _requestPriorityRepository.GetByIdAsync(id);
            if (priority is null)
                throw AppErrors.RequestPriorityNotFound;

            _requestPriorityRepository.Remove(priority);
            await _requestPriorityRepository.SaveChangesAsync();
        }

        /// <summary>
        /// Mevcut varsayılan önceliği kaldırır (tek varsayılan kuralı).
        /// </summary>
        private async Task ClearExistingDefaultAsync(Guid? excludeId = null)
        {
            var currentDefaults = await _requestPriorityRepository
                .GetWhere(p => p.IsDefault && (excludeId == null || p.Id != excludeId), tracking: true)
                .ToListAsync();

            foreach (var item in currentDefaults)
            {
                item.IsDefault = false;
                item.UpdatedDate = DateTime.Now;
                _requestPriorityRepository.Update(item);
            }

            if (currentDefaults.Count > 0)
                await _requestPriorityRepository.SaveChangesAsync();
        }

        private static RequestPriorityResponse MapToResponse(RequestPriority p)
        {
            return new RequestPriorityResponse(
                p.Id, p.Name, p.Description, p.IsDefault, p.IsBlocked, p.CreatedDate, p.UpdatedDate);
        }
    }
}
