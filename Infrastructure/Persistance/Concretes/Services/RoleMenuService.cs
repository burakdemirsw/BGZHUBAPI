using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.RoleMenu;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class RoleMenuService : IRoleMenuService
    {
        private readonly IRoleMenuRepository _roleMenuRepository;

        public RoleMenuService(IRoleMenuRepository roleMenuRepository)
        {
            _roleMenuRepository = roleMenuRepository;
        }

        public async Task<List<RoleMenuResponse>> GetAllAsync()
        {
            var items = await _roleMenuRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(rm => MapToResponse(rm)).ToList();
        }

        public async Task<RoleMenuResponse> GetByIdAsync(Guid id)
        {
            var roleMenu = await _roleMenuRepository.GetByIdAsync(id);
            if (roleMenu is null)
                throw AppErrors.RoleMenuNotFound;

            return MapToResponse(roleMenu);
        }

        public async Task<List<RoleMenuResponse>> GetByRoleIdAsync(Guid roleId)
        {
            var items = await _roleMenuRepository
                .GetWhere(rm => rm.RoleId == roleId, tracking: false)
                .ToListAsync();
            return items.Select(rm => MapToResponse(rm)).ToList();
        }

        public async Task<RoleMenuResponse> CreateAsync(CreateRoleMenuRequest request)
        {
            var roleMenu = new RoleMenu
            {
                Id = Guid.NewGuid(),
                RoleId = request.RoleId,
                MenuId = request.MenuId,
                CanView = request.CanView,
                CanCreate = request.CanCreate,
                CanUpdate = request.CanUpdate,
                CanDelete = request.CanDelete,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _roleMenuRepository.AddAsync(roleMenu);
            await _roleMenuRepository.SaveChangesAsync();

            return MapToResponse(roleMenu);
        }

        public async Task UpdateAsync(Guid id, UpdateRoleMenuRequest request)
        {
            var roleMenu = await _roleMenuRepository.GetByIdAsync(id);
            if (roleMenu is null)
                throw AppErrors.RoleMenuNotFound;

            roleMenu.CanView = request.CanView;
            roleMenu.CanCreate = request.CanCreate;
            roleMenu.CanUpdate = request.CanUpdate;
            roleMenu.CanDelete = request.CanDelete;
            roleMenu.IsBlocked = request.IsBlocked;
            roleMenu.UpdatedDate = DateTime.UtcNow;

            _roleMenuRepository.Update(roleMenu);
            await _roleMenuRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var roleMenu = await _roleMenuRepository.GetByIdAsync(id);
            if (roleMenu is null)
                throw AppErrors.RoleMenuNotFound;

            _roleMenuRepository.Remove(roleMenu);
            await _roleMenuRepository.SaveChangesAsync();
        }

        private static RoleMenuResponse MapToResponse(RoleMenu rm)
        {
            return new RoleMenuResponse(
                rm.Id, rm.RoleId, rm.MenuId, rm.CanView, rm.CanCreate,
                rm.CanUpdate, rm.CanDelete, rm.IsBlocked, rm.CreatedDate, rm.UpdatedDate);
        }
    }
}
