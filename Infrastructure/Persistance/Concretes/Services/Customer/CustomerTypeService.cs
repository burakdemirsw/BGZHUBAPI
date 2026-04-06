using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerType;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class CustomerTypeService : ICustomerTypeService
    {
        private readonly ICustomerTypeRepository _repository;

        public CustomerTypeService(ICustomerTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<CustomerTypeResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x =>
                    x.CustomerTypeCode.ToLower().Contains(searchTerm) ||
                    (x.CustomerTypeDescription != null && x.CustomerTypeDescription.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "code" or "customertypecode" => request.SortDescending ? query.OrderByDescending(x => x.CustomerTypeCode) : query.OrderBy(x => x.CustomerTypeCode),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderBy(x => x.CustomerTypeCode)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<CustomerTypeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<CustomerTypeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<CustomerTypeResponse> CreateAsync(CreateCustomerTypeRequest request)
        {
            var entity = new CustomerType
            {
                Id = Guid.NewGuid(),
                CustomerTypeCode = request.CustomerTypeCode,
                CustomerTypeDescription = request.CustomerTypeDescription,
                IsActive = true,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateCustomerTypeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerTypeNotFound;

            entity.CustomerTypeCode = request.CustomerTypeCode;
            entity.CustomerTypeDescription = request.CustomerTypeDescription;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerTypeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static CustomerTypeResponse MapToResponse(CustomerType x)
        {
            return new CustomerTypeResponse(
                x.Id, x.CustomerTypeCode, x.CustomerTypeDescription, x.IsActive,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
