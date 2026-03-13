using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Role;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RoleService : IRoleService
    {
        private readonly IRoleRepository _roleRepository;

        public RoleService(IRoleRepository roleRepository)
        {
            _roleRepository = roleRepository;
        }

        public async Task<List<RoleResponse>> GetAllAsync()
        {
            var roles = await _roleRepository.GetAll(tracking: false).ToListAsync();
            return roles.Select(r => MapToResponse(r)).ToList();
        }

        public async Task<RoleResponse> GetByIdAsync(Guid id)
        {
            var role = await _roleRepository.GetByIdAsync(id);
            if (role is null)
                throw AppErrors.RoleNotFound;

            return MapToResponse(role);
        }

        public async Task<RoleResponse> CreateAsync(CreateRoleRequest request)
        {
            var role = new Role
            {
                Id = Guid.NewGuid(),
                RoleDescription = request.RoleDescription,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _roleRepository.AddAsync(role);
            await _roleRepository.SaveChangesAsync();

            return MapToResponse(role);
        }

        public async Task UpdateAsync(Guid id, UpdateRoleRequest request)
        {
            var role = await _roleRepository.GetByIdAsync(id);
            if (role is null)
                throw AppErrors.RoleNotFound;

            role.RoleDescription = request.RoleDescription;
            role.UpdatedDate = DateTime.UtcNow;

            _roleRepository.Update(role);
            await _roleRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var role = await _roleRepository.GetByIdAsync(id);
            if (role is null)
                throw AppErrors.RoleNotFound;

            _roleRepository.Remove(role);
            await _roleRepository.SaveChangesAsync();
        }

        private static RoleResponse MapToResponse(Role r)
        {
            return new RoleResponse(r.Id, r.RoleDescription, r.CreatedDate, r.UpdatedDate);
        }
    }
}
