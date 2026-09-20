using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.Tag;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Communication
{
    public class TagService : ITagService
    {
        private readonly ITagRepository _repository;

        public TagService(ITagRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<TagResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository
                .GetWhere(t => t.CompanyId == request.CompanyId, tracking: false);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(t => t.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(t => t.Name) : query.OrderBy(t => t.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(t => t.CreatedDate) : query.OrderBy(t => t.CreatedDate),
                _ => query.OrderBy(t => t.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<TagResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<TagResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.TagNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<TagResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _repository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<TagResponse> CreateAsync(CreateTagRequest request)
        {
            var entity = new Tag
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                Name = request.Name,
                ColorCode = request.ColorCode,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateTagRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.TagNotFound;

            entity.Name = request.Name;
            entity.ColorCode = request.ColorCode;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.TagNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static TagResponse MapToResponse(Tag x)
        {
            return new TagResponse(
                x.Id, x.UserId, x.CompanyId, x.Name, x.ColorCode, x.IsBlocked,
                x.CreatedDate, x.UpdatedDate);
        }

        public async Task<List<TagResponse>> GetByCompanyIdAsync(Guid companyId)
        {
            var items = await _repository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }
    }
}
