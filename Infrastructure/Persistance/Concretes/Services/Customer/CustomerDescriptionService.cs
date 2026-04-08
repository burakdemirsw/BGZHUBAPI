using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.CustomerDescription;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class CustomerDescriptionService : ICustomerDescriptionService
    {
        private readonly ICustomerDescriptionRepository _repository;

        public CustomerDescriptionService(ICustomerDescriptionRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<CustomerDescriptionResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x => x.Description.ToLower().Contains(searchTerm));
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

            return PagedResult<CustomerDescriptionResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<CustomerDescriptionResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerDescriptionNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<CustomerDescriptionResponse>> GetByCustomerIdAsync(Guid customerId)
        {
            var items = await _repository
                .GetWhere(x => x.CustomerId == customerId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<CustomerDescriptionResponse> CreateAsync(CreateCustomerDescriptionRequest request)
        {
            var entity = new CustomerDescription
            {
                Id = Guid.NewGuid(),
                CustomerId = request.CustomerId,
                LangCode = request.LangCode,
                FirstName = request.FirstName,
                LastName = request.LastName,
                Description = request.Description,
                TaxNumber = request.TaxNumber,
                TaxOfficeCode = request.TaxOfficeCode,
                IsIndividualCustomer = request.IsIndividualCustomer,
                IdentityNumber = request.IdentityNumber,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateCustomerDescriptionRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerDescriptionNotFound;

            entity.CustomerId = request.CustomerId;
            entity.LangCode = request.LangCode;
            entity.FirstName = request.FirstName;
            entity.LastName = request.LastName;
            entity.Description = request.Description;
            entity.TaxNumber = request.TaxNumber;
            entity.TaxOfficeCode = request.TaxOfficeCode;
            entity.IsIndividualCustomer = request.IsIndividualCustomer;
            entity.IdentityNumber = request.IdentityNumber;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CustomerDescriptionNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static CustomerDescriptionResponse MapToResponse(CustomerDescription x)
        {
            return new CustomerDescriptionResponse(
                x.Id, x.CustomerId, x.LangCode, x.FirstName, x.LastName,
                x.Description, x.TaxNumber, x.TaxOfficeCode, x.IsIndividualCustomer,
                x.IdentityNumber, x.CreatedDate, x.UpdatedDate);
        }
    }
}
