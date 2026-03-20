using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.DTOs.Common;
using Application.DTOs.UserType;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class UserTypeService : IUserTypeService
    {
        private readonly IUserTypeRepository _repository;

        public UserTypeService(IUserTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<UserTypeResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x =>
                    x.Name.ToLower().Contains(searchTerm) ||
                    x.Code.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(x => x.Name) : query.OrderBy(x => x.Name),
                "code" => request.SortDescending ? query.OrderByDescending(x => x.Code) : query.OrderBy(x => x.Code),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderBy(x => x.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<UserTypeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<UserTypeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.UserTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<UserTypeResponse> GetByCodeAsync(string code)
        {
            var entity = await _repository
                .GetSingleAsync(x => x.Code == code, tracking: false);
            if (entity is null)
                throw AppErrors.UserTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<UserTypeResponse> CreateAsync(CreateUserTypeRequest request)
        {
            // Unique kontrolleri
            var existingByCode = await _repository
                .GetSingleAsync(x => x.Code == request.Code, tracking: false);
            if (existingByCode is not null)
                throw AppErrors.UserTypeCodeAlreadyExists;

            var existingByName = await _repository
                .GetSingleAsync(x => x.Name == request.Name, tracking: false);
            if (existingByName is not null)
                throw AppErrors.UserTypeNameAlreadyExists;

            var entity = new UserType
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Code = request.Code,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateUserTypeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.UserTypeNotFound;

            // Unique kontrolleri (kendisi hariç)
            var existingByCode = await _repository
                .GetSingleAsync(x => x.Code == request.Code && x.Id != id, tracking: false);
            if (existingByCode is not null)
                throw AppErrors.UserTypeCodeAlreadyExists;

            var existingByName = await _repository
                .GetSingleAsync(x => x.Name == request.Name && x.Id != id, tracking: false);
            if (existingByName is not null)
                throw AppErrors.UserTypeNameAlreadyExists;

            entity.Name = request.Name;
            entity.Code = request.Code;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.UserTypeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static UserTypeResponse MapToResponse(UserType x)
        {
            return new UserTypeResponse(x.Id, x.Name, x.Code, x.CreatedDate, x.UpdatedDate);
        }
    }
}
