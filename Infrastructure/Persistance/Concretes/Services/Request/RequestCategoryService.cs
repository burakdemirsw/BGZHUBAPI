using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.RequestCategory;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RequestCategoryService : IRequestCategoryService
    {
        private readonly IRequestCategoryRepository _requestCategoryRepository;

        public RequestCategoryService(IRequestCategoryRepository requestCategoryRepository)
        {
            _requestCategoryRepository = requestCategoryRepository;
        }

        public async Task<PagedResult<RequestCategoryResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _requestCategoryRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(c => c.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(c => c.Name) : query.OrderBy(c => c.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(c => c.CreatedDate) : query.OrderBy(c => c.CreatedDate),
                _ => query.OrderBy(c => c.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(c => MapToResponse(c))
                .ToListAsync();

            return PagedResult<RequestCategoryResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<RequestCategoryResponse> GetByIdAsync(Guid id)
        {
            var category = await _requestCategoryRepository.GetByIdAsync(id);
            if (category is null)
                throw AppErrors.RequestCategoryNotFound;

            return MapToResponse(category);
        }

        public async Task<RequestCategoryResponse> CreateAsync(CreateRequestCategoryRequest request)
        {
            var category = new RequestCategory
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _requestCategoryRepository.AddAsync(category);
            await _requestCategoryRepository.SaveChangesAsync();

            return MapToResponse(category);
        }

        public async Task UpdateAsync(Guid id, UpdateRequestCategoryRequest request)
        {
            var category = await _requestCategoryRepository.GetByIdAsync(id);
            if (category is null)
                throw AppErrors.RequestCategoryNotFound;

            category.Name = request.Name;
            category.Description = request.Description;
            category.IsBlocked = request.IsBlocked;
            category.UpdatedDate = DateTime.UtcNow;

            _requestCategoryRepository.Update(category);
            await _requestCategoryRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var category = await _requestCategoryRepository.GetByIdAsync(id);
            if (category is null)
                throw AppErrors.RequestCategoryNotFound;

            _requestCategoryRepository.Remove(category);
            await _requestCategoryRepository.SaveChangesAsync();
        }

        private static RequestCategoryResponse MapToResponse(RequestCategory c)
        {
            return new RequestCategoryResponse(
                c.Id, c.Name, c.Description, c.IsBlocked, c.CreatedDate, c.UpdatedDate);
        }
    }
}
