using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.ContactType;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class ContactTypeService : IContactTypeService
    {
        private readonly IContactTypeRepository _repository;

        public ContactTypeService(IContactTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<ContactTypeResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<ContactTypeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ContactTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<ContactTypeResponse> CreateAsync(CreateContactTypeRequest request)
        {
            var entity = new ContactType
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

        public async Task UpdateAsync(Guid id, UpdateContactTypeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ContactTypeNotFound;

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
                throw AppErrors.ContactTypeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static ContactTypeResponse MapToResponse(ContactType x)
        {
            return new ContactTypeResponse(
                x.Id, x.Name, x.Description, x.IsBlocked,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
