using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerContact;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class CustomerContactService : ICustomerContactService
    {
        private readonly ICustomerContactRepository _repository;

        public CustomerContactService(ICustomerContactRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<CustomerContactResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x => x.Value.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "value" => request.SortDescending ? query.OrderByDescending(x => x.Value) : query.OrderBy(x => x.Value),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<CustomerContactResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<CustomerContactResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerContactNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<CustomerContactResponse>> GetByCustomerIdAsync(Guid customerId)
        {
            var items = await _repository
                .GetWhere(x => x.CustomerId == customerId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<CustomerContactResponse> CreateAsync(CreateCustomerContactRequest request)
        {
            var entity = new CustomerContact
            {
                Id = Guid.NewGuid(),
                CustomerId = request.CustomerId,
                ContactTypeId = request.ContactTypeId,
                Value = request.Value,
                IsDefault = request.IsDefault,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateCustomerContactRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerContactNotFound;

            entity.CustomerId = request.CustomerId;
            entity.ContactTypeId = request.ContactTypeId;
            entity.Value = request.Value;
            entity.IsDefault = request.IsDefault;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerContactNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static CustomerContactResponse MapToResponse(CustomerContact x)
        {
            return new CustomerContactResponse(
                x.Id, x.CustomerId, x.ContactTypeId, x.Value, x.IsDefault, x.IsBlocked,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
