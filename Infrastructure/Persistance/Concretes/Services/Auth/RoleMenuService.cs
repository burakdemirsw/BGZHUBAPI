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
        private readonly IRoleUserRepository _roleUserRepository;

        public RoleMenuService(IRoleMenuRepository roleMenuRepository, IRoleUserRepository roleUserRepository)
        {
            _roleMenuRepository = roleMenuRepository;
            _roleUserRepository = roleUserRepository;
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

        public async Task<List<UserMenuResponse>> GetMenusByUserIdAsync(Guid userId)
        {
            // Kullanıcının tüm rollerini bul
            var userRoleIds = await _roleUserRepository
                .GetWhere(ru => ru.UserId == userId, tracking: false)
                .Select(ru => ru.RoleId)
                .ToListAsync();

            if (!userRoleIds.Any())
                return [];

            // Bu rollere ait tüm menüleri bul (IsBlocked = false olanlar)
            var menus = await _roleMenuRepository
                .GetWhere(rm => userRoleIds.Contains(rm.RoleId) && !rm.IsBlocked, tracking: false)
                .Include(rm => rm.Menu)
                .Where(rm => !rm.Menu.IsBlocked)
                .Select(rm => rm.Menu)
                .Distinct()
                .OrderBy(m => m.OrderIndex)
                .ToListAsync();

            return menus.Select(m => new UserMenuResponse(
                m.Id,
                m.Name,
                m.Description,
                m.Url,
                m.Icon,
                m.ColorCode,
                m.OrderIndex,
                m.IsInvisible,
                m.IsTitle,
                m.ParentId
            )).ToList();
        }

        /// <summary>
        /// Kullanıcının belirli bir URL'ye erişim yetkisi olup olmadığını kontrol eder.
        /// Kullanıcının herhangi bir rolünde bu endpoint tanımlıysa true döner.
        /// </summary>
        public async Task<bool> IsUserAuthorizedMenuAsync(Guid userId, string url)
        {
            // URL'yi normalize et (başındaki / karakterini kaldır, küçük harfe çevir)
            var normalizedUrl = url.TrimStart('/').ToLowerInvariant();
            var normalizedUrlWithSlash = "/" + normalizedUrl;

            // Kullanıcının tüm rollerini bul
            var userRoleIds = await _roleUserRepository
                .GetWhere(ru => ru.UserId == userId, tracking: false)
                .Select(ru => ru.RoleId)
                .ToListAsync();

            if (!userRoleIds.Any())
                return false;

            // Bu rollere ait ve verilen URL'ye sahip aktif (IsBlocked = false) menü var mı kontrol et
            // Her iki URL formatını da kontrol et (/ ile ve / olmadan)
            var hasAccess = await _roleMenuRepository
                .GetWhere(rm => userRoleIds.Contains(rm.RoleId) && !rm.IsBlocked, tracking: false)
                .Include(rm => rm.Menu)
                .AnyAsync(rm => !rm.Menu.IsBlocked && 
                    (rm.Menu.Url.ToLower() == normalizedUrl || rm.Menu.Url.ToLower() == normalizedUrlWithSlash));

            return hasAccess;
        }

        public async Task<RoleMenuResponse> CreateAsync(CreateRoleMenuRequest request)
        {
            var roleMenu = new RoleMenu
            {
                Id = Guid.NewGuid(),
                RoleId = request.RoleId,
                MenuId = request.MenuId,

                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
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
            roleMenu.IsBlocked = request.IsBlocked;
            roleMenu.UpdatedDate = DateTime.Now;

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
                rm.Id, rm.RoleId, rm.MenuId, rm.IsBlocked, rm.CreatedDate, rm.UpdatedDate);
        }
    }
}
