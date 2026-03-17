using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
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

        public async Task<List<CustomerDescriptionResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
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
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
            entity.UpdatedDate = DateTime.UtcNow;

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
                x.Description, x.CreatedDate, x.UpdatedDate);
        }
    }
}
