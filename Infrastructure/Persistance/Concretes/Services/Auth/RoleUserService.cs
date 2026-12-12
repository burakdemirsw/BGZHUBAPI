using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Ai.Domain.Entities;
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
            var items = await _roleUserRepository.GetAll(tracking: false)
                .Include(ru => ru.Role)
                .ToListAsync();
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
                .Include(ru => ru.Role)
                .ToListAsync();
            return items.Select(ru => MapToResponse(ru)).ToList();
        }

        public async Task<List<RoleUserResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _roleUserRepository
                .GetWhere(ru => ru.UserId == userId, tracking: false)
                .Include(ru => ru.Role)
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
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _roleUserRepository.AddAsync(roleUser);
            await _roleUserRepository.SaveChangesAsync();

            return MapToResponse(roleUser);
        }

        public async Task<BulkRoleUserResponse> CreateBulkAsync(CreateBulkRoleUserRequest request)
        {
            var createdItems = new List<RoleUserResponse>();
            var errors = new List<string>();
            var successCount = 0;
            var failedCount = 0;

            if (request.RoleUsers is null || !request.RoleUsers.Any())
            {
                return new BulkRoleUserResponse(0, 0, 0, [], ["İstek listesi boş olamaz."]);
            }

            // Mevcut RoleUser ilişkilerini kontrol et (duplicateları önlemek için)
            var existingPairs = await _roleUserRepository
                .GetAll(tracking: false)
                .Select(ru => new { ru.RoleId, ru.UserId })
                .ToListAsync();

            var roleUsersToAdd = new List<RoleUser>();

            foreach (var item in request.RoleUsers)
            {
                try
                {
                    // Duplicate kontrolü
                    if (existingPairs.Any(ep => ep.RoleId == item.RoleId && ep.UserId == item.UserId))
                    {
                        errors.Add($"RoleId: {item.RoleId}, UserId: {item.UserId} ilişkisi zaten mevcut.");
                        failedCount++;
                        continue;
                    }

                    // Aynı batch içinde duplicate kontrolü
                    if (roleUsersToAdd.Any(ru => ru.RoleId == item.RoleId && ru.UserId == item.UserId))
                    {
                        errors.Add($"RoleId: {item.RoleId}, UserId: {item.UserId} birden fazla kez gönderilmiş.");
                        failedCount++;
                        continue;
                    }

                    var roleUser = new RoleUser
                    {
                        Id = Guid.NewGuid(),
                        RoleId = item.RoleId,
                        UserId = item.UserId,
                        CreatedDate = DateTime.Now,
                        UpdatedDate = DateTime.Now
                    };

                    roleUsersToAdd.Add(roleUser);
                }
                catch (Exception ex)
                {
                    errors.Add($"RoleId: {item.RoleId}, UserId: {item.UserId} için hata: {ex.Message}");
                    failedCount++;
                }
            }

            // Toplu ekleme
            if (roleUsersToAdd.Any())
            {
                await _roleUserRepository.AddRangeAsync(roleUsersToAdd);
                await _roleUserRepository.SaveChangesAsync();

                createdItems = roleUsersToAdd.Select(ru => MapToResponse(ru)).ToList();
                successCount = roleUsersToAdd.Count;
            }

            return new BulkRoleUserResponse(
                request.RoleUsers.Count,
                successCount,
                failedCount,
                createdItems,
                errors
            );
        }

        public async Task UpdateAsync(Guid id, UpdateRoleUserRequest request)
        {
            var roleUser = await _roleUserRepository.GetByIdAsync(id);
            if (roleUser is null)
                throw AppErrors.RoleUserNotFound;

            roleUser.RoleId = request.RoleId;
            roleUser.UserId = request.UserId;
            roleUser.UpdatedDate = DateTime.Now;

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

        public Task<bool> IsInRoleAsync(Guid userId, string roleDescription, CancellationToken cancellationToken = default)
        {
            return _roleUserRepository
                .GetWhere(ru => ru.UserId == userId && ru.Role.RoleDescription == roleDescription, tracking: false)
                .AnyAsync(cancellationToken);
        }

        private static RoleUserResponse MapToResponse(RoleUser ru)
        {
            return new RoleUserResponse(ru.Id, ru.RoleId, ru.UserId, ru.Role?.RoleDescription ?? string.Empty, ru.CreatedDate, ru.UpdatedDate);
        }
    }
}
