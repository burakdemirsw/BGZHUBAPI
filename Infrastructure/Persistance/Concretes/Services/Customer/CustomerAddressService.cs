using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerAddress;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class CustomerAddressService : ICustomerAddressService
    {
        private readonly ICustomerAddressRepository _repository;

        public CustomerAddressService(ICustomerAddressRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<CustomerAddressResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x => 
                    x.AddressLine.ToLower().Contains(searchTerm) ||
                    (x.PostalCode != null && x.PostalCode.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<CustomerAddressResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<CustomerAddressResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerAddressNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<CustomerAddressResponse>> GetByCustomerIdAsync(Guid customerId)
        {
            var items = await _repository
                .GetWhere(x => x.CustomerId == customerId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<CustomerAddressResponse> CreateAsync(CreateCustomerAddressRequest request)
        {
            var entity = new CustomerAddress
            {
                Id = Guid.NewGuid(),
                CustomerId = request.CustomerId,
                AddressTypeId = request.AddressTypeId,
                CountryId = request.CountryId,
                CityId = request.CityId,
                DistrictId = request.DistrictId,
                AddressLine = request.AddressLine,
                PostalCode = request.PostalCode,
                IsDefault = request.IsDefault,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateCustomerAddressRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerAddressNotFound;

            entity.CustomerId = request.CustomerId;
            entity.AddressTypeId = request.AddressTypeId;
            entity.CountryId = request.CountryId;
            entity.CityId = request.CityId;
            entity.DistrictId = request.DistrictId;
            entity.AddressLine = request.AddressLine;
            entity.PostalCode = request.PostalCode;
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
                throw AppErrors.CustomerAddressNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static CustomerAddressResponse MapToResponse(CustomerAddress x)
        {
            return new CustomerAddressResponse(
                x.Id, x.CustomerId, x.AddressTypeId, x.CountryId, x.CityId, x.DistrictId,
                x.AddressLine, x.PostalCode, x.IsDefault, x.IsBlocked,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
