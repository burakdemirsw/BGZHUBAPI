using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Shortcut;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class ShortcutService : IShortcutService
    {
        private readonly IShortcutTypeRepository _shortcutTypeRepository;
        private readonly IShortcutRepository _shortcutRepository;

        public ShortcutService(
            IShortcutTypeRepository shortcutTypeRepository,
            IShortcutRepository shortcutRepository)
        {
            _shortcutTypeRepository = shortcutTypeRepository;
            _shortcutRepository = shortcutRepository;
        }

        // ══════════════════════════════════════
        //  SHORTCUT TYPE
        // ══════════════════════════════════════

        public async Task<PagedResult<ShortcutTypeResponse>> GetShortcutTypesPagedAsync(PaginationRequest request)
        {
            var query = _shortcutTypeRepository
                .GetAll(tracking: false)
                .Include(st => st.User)
                .AsQueryable();

            // Zorunlu: CompanyId ile filtrele
            query = query.Where(st => st.User != null && st.User.CompanyId == request.CompanyId);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(st => st.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(st => st.Name) : query.OrderBy(st => st.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(st => st.CreatedDate) : query.OrderBy(st => st.CreatedDate),
                _ => query.OrderBy(st => st.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToShortcutTypeResponse(x))
                .ToListAsync();

            return PagedResult<ShortcutTypeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ShortcutTypeResponse> GetShortcutTypeByIdAsync(Guid id)
        {
            var item = await _shortcutTypeRepository.GetByIdAsync(id);
            if (item is null)
                throw AppErrors.ShortcutTypeNotFound;

            return MapToShortcutTypeResponse(item);
        }

        public async Task<List<ShortcutTypeResponse>> GetShortcutTypesByUserIdAsync(Guid userId)
        {
            var items = await _shortcutTypeRepository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(MapToShortcutTypeResponse).ToList();
        }

        public async Task<ShortcutTypeResponse> CreateShortcutTypeAsync(CreateShortcutTypeRequest request)
        {
            // Aynı kullanıcı için aynı isimde ShortcutType kontrolü (UQ_ShortcutTypes_UserId_Name)
            var existing = await _shortcutTypeRepository
                .GetWhere(x => x.UserId == request.UserId && x.Name == request.Name, tracking: false)
                .FirstOrDefaultAsync();

            if (existing is not null)
                throw AppErrors.ShortcutTypeNameAlreadyExists;

            var entity = new ShortcutType
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                Name = request.Name,
                Description = request.Description,
                ColorCode = request.ColorCode,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _shortcutTypeRepository.AddAsync(entity);
            await _shortcutTypeRepository.SaveChangesAsync();

            return MapToShortcutTypeResponse(entity);
        }

        public async Task UpdateShortcutTypeAsync(Guid id, UpdateShortcutTypeRequest request)
        {
            var entity = await _shortcutTypeRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ShortcutTypeNotFound;

            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.ColorCode = request.ColorCode;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.Now;

            _shortcutTypeRepository.Update(entity);
            await _shortcutTypeRepository.SaveChangesAsync();
        }

        public async Task DeleteShortcutTypeAsync(Guid id)
        {
            var entity = await _shortcutTypeRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ShortcutTypeNotFound;

            _shortcutTypeRepository.Remove(entity);
            await _shortcutTypeRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  SHORTCUT
        // ══════════════════════════════════════

        public async Task<PagedResult<ShortcutResponse>> GetShortcutsPagedAsync(PaginationRequest request)
        {
            var query = _shortcutRepository.GetAll(tracking: false)
                .Include(x => x.ShortcutType)
                .Where(x => x.CompanyId == request.CompanyId)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(s => 
                    s.ShortCode.ToLower().Contains(searchTerm) ||
                    s.Content.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "shortcode" => request.SortDescending ? query.OrderByDescending(s => s.ShortCode) : query.OrderBy(s => s.ShortCode),
                "createddate" => request.SortDescending ? query.OrderByDescending(s => s.CreatedDate) : query.OrderBy(s => s.CreatedDate),
                _ => query.OrderBy(s => s.ShortCode)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToShortcutResponse(x))
                .ToListAsync();

            return PagedResult<ShortcutResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ShortcutResponse> GetShortcutByIdAsync(Guid id)
        {
            var item = await _shortcutRepository
                .GetWhere(x => x.Id == id, tracking: false)
                .Include(x => x.ShortcutType)
                .FirstOrDefaultAsync();

            if (item is null)
                throw AppErrors.ShortcutNotFound;

            return MapToShortcutResponse(item);
        }

        public async Task<List<ShortcutResponse>> GetShortcutsByUserIdAsync(Guid userId)
        {
            var items = await _shortcutRepository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .Include(x => x.ShortcutType)
                .ToListAsync();
            return items.Select(MapToShortcutResponse).ToList();
        }

        public async Task<List<ShortcutResponse>> GetShortcutsByTypeIdAsync(Guid typeId)
        {
            var items = await _shortcutRepository
                .GetWhere(x => x.ShortcutTypeId == typeId, tracking: false)
                .Include(x => x.ShortcutType)
                .ToListAsync();
            return items.Select(MapToShortcutResponse).ToList();
        }

        public async Task<List<ShortcutResponse>> GetSharedShortcutsAsync()
        {
            var items = await _shortcutRepository
                .GetWhere(x => x.IsShared, tracking: false)
                .Include(x => x.ShortcutType)
                .ToListAsync();
            return items.Select(MapToShortcutResponse).ToList();
        }

        public async Task<ShortcutResponse?> GetShortcutByShortCodeAsync(Guid userId, string shortCode)
        {
            var item = await _shortcutRepository
                .GetWhere(x => x.UserId == userId && x.ShortCode == shortCode, tracking: false)
                .Include(x => x.ShortcutType)
                .FirstOrDefaultAsync();

            return item is null ? null : MapToShortcutResponse(item);
        }

        public async Task<ShortcutResponse> CreateShortcutAsync(CreateShortcutRequest request)
        {
            // ShortCode benzersizlik kontrolü (kullanıcı bazlı)
            var existing = await _shortcutRepository
                .GetWhere(x => x.UserId == request.UserId && x.ShortCode == request.ShortCode, tracking: false)
                .FirstOrDefaultAsync();

            if (existing is not null)
                throw AppErrors.ShortcutShortCodeAlreadyExists;

            var entity = new Shortcut
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                ShortcutTypeId = request.ShortcutTypeId,
                Name = request.Name,
                ShortCode = request.ShortCode,
                Content = request.Content,
                IsShared = request.IsShared,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _shortcutRepository.AddAsync(entity);
            await _shortcutRepository.SaveChangesAsync();

            // ShortcutType bilgisini almak için tekrar çek
            if (entity.ShortcutTypeId.HasValue)
            {
                var type = await _shortcutTypeRepository.GetByIdAsync(entity.ShortcutTypeId.Value);
                entity.ShortcutType = type;
            }

            return MapToShortcutResponse(entity);
        }

        public async Task UpdateShortcutAsync(Guid id, UpdateShortcutRequest request)
        {
            var entity = await _shortcutRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ShortcutNotFound;

            // ShortCode değiştiyse benzersizlik kontrolü
            if (entity.ShortCode != request.ShortCode)
            {
                var existing = await _shortcutRepository
                    .GetWhere(x => x.UserId == entity.UserId && x.ShortCode == request.ShortCode && x.Id != id, tracking: false)
                    .FirstOrDefaultAsync();

                if (existing is not null)
                    throw AppErrors.ShortcutShortCodeAlreadyExists;
            }

            entity.ShortcutTypeId = request.ShortcutTypeId;
            entity.Name = request.Name;
            entity.ShortCode = request.ShortCode;
            entity.Content = request.Content;
            entity.IsShared = request.IsShared;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.Now;

            _shortcutRepository.Update(entity);
            await _shortcutRepository.SaveChangesAsync();
        }

        public async Task DeleteShortcutAsync(Guid id)
        {
            var entity = await _shortcutRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ShortcutNotFound;

            _shortcutRepository.Remove(entity);
            await _shortcutRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static ShortcutTypeResponse MapToShortcutTypeResponse(ShortcutType entity)
        {
            return new ShortcutTypeResponse(
                entity.Id,
                entity.UserId,
                entity.Name,
                entity.Description,
                entity.ColorCode,
                entity.IsBlocked,
                entity.CreatedDate,
                entity.UpdatedDate);
        }

        private static ShortcutResponse MapToShortcutResponse(Shortcut entity)
        {
            return new ShortcutResponse(
                entity.Id,
                entity.UserId,
                entity.CompanyId,
                entity.ShortcutTypeId,
                entity.ShortcutType?.Name,
                entity.Name,
                entity.ShortCode,
                entity.Content,
                entity.IsShared,
                entity.IsBlocked,
                entity.CreatedDate,
                entity.UpdatedDate);
        }
    }
}
