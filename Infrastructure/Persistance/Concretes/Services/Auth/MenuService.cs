using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Menu;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class MenuService : IMenuService
    {
        private readonly IMenuRepository _menuRepository;

        public MenuService(IMenuRepository menuRepository)
        {
            _menuRepository = menuRepository;
        }

        public async Task<List<MenuResponse>> GetAllAsync()
        {
            var menus = await _menuRepository.GetAll(tracking: false).ToListAsync();
            return menus.Select(m => MapToResponse(m)).ToList();
        }

        public async Task<MenuResponse> GetByIdAsync(Guid id)
        {
            var menu = await _menuRepository.GetByIdAsync(id);
            if (menu is null)
                throw AppErrors.MenuNotFound;

            return MapToResponse(menu);
        }

        public async Task<MenuResponse> CreateAsync(CreateMenuRequest request)
        {
            var menu = new Menu
            {
                Id = Guid.NewGuid(),
                ParentId = request.ParentId,
                Name = request.Name,
                Description = request.Description,
                Url = request.Url,
                Icon = request.Icon,
                ColorCode = request.ColorCode,
                OrderIndex = request.OrderIndex,
                IsBlocked = false,
                IsInvisible = request.IsInvisible,
                IsTitle = request.IsTitle,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _menuRepository.AddAsync(menu);
            await _menuRepository.SaveChangesAsync();

            return MapToResponse(menu);
        }

        public async Task UpdateAsync(Guid id, UpdateMenuRequest request)
        {
            var menu = await _menuRepository.GetByIdAsync(id);
            if (menu is null)
                throw AppErrors.MenuNotFound;

            menu.ParentId = request.ParentId;
            menu.Name = request.Name;
            menu.Description = request.Description;
            menu.Url = request.Url;
            menu.Icon = request.Icon;
            menu.ColorCode = request.ColorCode;
            menu.OrderIndex = request.OrderIndex;
            menu.IsBlocked = request.IsBlocked;
            menu.IsInvisible = request.IsInvisible;
            menu.IsTitle = request.IsTitle;
            menu.UpdatedDate = DateTime.Now;

            _menuRepository.Update(menu);
            await _menuRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var menu = await _menuRepository.GetByIdAsync(id);
            if (menu is null)
                throw AppErrors.MenuNotFound;

            _menuRepository.Remove(menu);
            await _menuRepository.SaveChangesAsync();
        }

        public async Task ArrangeAsync(ArrangeMenusRequest request)
        {
            if (request?.Items is null || request.Items.Count == 0)
                throw AppErrors.MenuArrangeEmpty;

            foreach (var item in request.Items)
            {
                var name = item.Name?.Trim();
                if (string.IsNullOrEmpty(name) || name.Length > 100)
                    throw AppErrors.MenuNameInvalid;
            }

            var ids = request.Items.Select(i => i.Id).Distinct().ToList();
            var menus = await _menuRepository.GetWhere(m => ids.Contains(m.Id)).ToListAsync();
            if (menus.Count != ids.Count)
                throw AppErrors.MenuNotFound;

            // Tek SaveChanges: sıralama yarıda kalıp kardeşler karışık sırada kalmasın
            var menuById = menus.ToDictionary(m => m.Id);
            foreach (var item in request.Items)
            {
                var menu = menuById[item.Id];
                menu.Name = item.Name.Trim();
                menu.OrderIndex = item.OrderIndex;
                menu.IsTitle = item.IsTitle;
                menu.UpdatedDate = DateTime.Now;
            }

            await _menuRepository.SaveChangesAsync();
        }

        private static MenuResponse MapToResponse(Menu m)
        {
            return new MenuResponse(
                m.Id, m.ParentId, m.Name, m.Description, m.Url,
                m.Icon, m.ColorCode, m.OrderIndex, m.IsBlocked, m.IsInvisible, m.IsTitle, m.CreatedDate, m.UpdatedDate);
        }
    }
}
