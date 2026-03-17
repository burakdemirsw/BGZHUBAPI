using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.AddressType;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class AddressTypeService : IAddressTypeService
    {
        private readonly IAddressTypeRepository _repository;

        public AddressTypeService(IAddressTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<AddressTypeResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<AddressTypeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.AddressTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<AddressTypeResponse> CreateAsync(CreateAddressTypeRequest request)
        {
            var entity = new AddressType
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

        public async Task UpdateAsync(Guid id, UpdateAddressTypeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.AddressTypeNotFound;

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
                throw AppErrors.AddressTypeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static AddressTypeResponse MapToResponse(AddressType x)
        {
            return new AddressTypeResponse(
                x.Id, x.Name, x.Description, x.IsBlocked,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
