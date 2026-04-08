using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.TaxOffice;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class TaxOfficeService : ITaxOfficeService
    {
        private readonly ITaxOfficeRepository _repository;

        public TaxOfficeService(ITaxOfficeRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<TaxOfficeResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x => x.TaxOfficeDescription.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "taxofficedescription" => request.SortDescending ? query.OrderByDescending(x => x.TaxOfficeDescription) : query.OrderBy(x => x.TaxOfficeDescription),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderBy(x => x.TaxOfficeDescription)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<TaxOfficeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<TaxOfficeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.TaxOfficeNotFound;

            return MapToResponse(entity);
        }

        public async Task<TaxOfficeResponse> CreateAsync(CreateTaxOfficeRequest request)
        {
            var entity = new TaxOffice
            {
                Id = Guid.NewGuid(),
                TaxOfficeDescription = request.TaxOfficeDescription,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateTaxOfficeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.TaxOfficeNotFound;

            entity.TaxOfficeDescription = request.TaxOfficeDescription;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.TaxOfficeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static TaxOfficeResponse MapToResponse(TaxOffice x)
        {
            return new TaxOfficeResponse(
                x.Id, x.TaxOfficeDescription, x.IsBlocked,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
