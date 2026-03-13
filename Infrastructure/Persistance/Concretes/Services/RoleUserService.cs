using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RoleUserService : IRoleUserService
    {
        private readonly IRoleUserRepository _roleUserRepository;

        public RoleUserService(IRoleUserRepository roleUserRepository)
        {
            _roleUserRepository = roleUserRepository;
        }

        public async Task<List<RoleUserResponse>> GetAllAsync()
        {
            var items = await _roleUserRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(ru => MapToResponse(ru)).ToList();
        }

        public async Task<RoleUserResponse> GetByIdAsync(Guid id)
        {
            var roleUser = await _roleUserRepository.GetByIdAsync(id);
            if (roleUser is null)
                throw AppErrors.RoleUserNotFound;

            return MapToResponse(roleUser);
        }

        public async Task<List<RoleUserResponse>> GetByRoleIdAsync(Guid roleId)
        {
            var items = await _roleUserRepository
                .GetWhere(ru => ru.RoleId == roleId, tracking: false)
                .ToListAsync();
            return items.Select(ru => MapToResponse(ru)).ToList();
        }

        public async Task<List<RoleUserResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _roleUserRepository
                .GetWhere(ru => ru.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(ru => MapToResponse(ru)).ToList();
        }

        public async Task<RoleUserResponse> CreateAsync(CreateRoleUserRequest request)
        {
            var roleUser = new RoleUser
            {
                Id = Guid.NewGuid(),
                RoleId = request.RoleId,
                UserId = request.UserId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _roleUserRepository.AddAsync(roleUser);
            await _roleUserRepository.SaveChangesAsync();

            return MapToResponse(roleUser);
        }

        public async Task UpdateAsync(Guid id, UpdateRoleUserRequest request)
        {
            var roleUser = await _roleUserRepository.GetByIdAsync(id);
            if (roleUser is null)
                throw AppErrors.RoleUserNotFound;

            roleUser.RoleId = request.RoleId;
            roleUser.UserId = request.UserId;
            roleUser.UpdatedDate = DateTime.UtcNow;

            _roleUserRepository.Update(roleUser);
            await _roleUserRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var roleUser = await _roleUserRepository.GetByIdAsync(id);
            if (roleUser is null)
                throw AppErrors.RoleUserNotFound;

            _roleUserRepository.Remove(roleUser);
            await _roleUserRepository.SaveChangesAsync();
        }

        private static RoleUserResponse MapToResponse(RoleUser ru)
        {
            return new RoleUserResponse(ru.Id, ru.RoleId, ru.UserId, ru.CreatedDate, ru.UpdatedDate);
        }
    }
}
