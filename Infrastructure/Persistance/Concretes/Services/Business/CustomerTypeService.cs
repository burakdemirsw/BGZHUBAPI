using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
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

        public async Task<List<CustomerTypeResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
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
                Name = request.Name,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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

            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.UtcNow;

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
                x.Id, x.Name, x.Description, x.IsBlocked,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
