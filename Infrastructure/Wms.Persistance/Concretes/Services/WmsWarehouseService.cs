using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Warehouse;
using Wms.Application.Repositories;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;

namespace Wms.Persistance.Concretes.Services
{
    public class WmsWarehouseService : IWmsWarehouseService
    {
        private readonly IWmsWarehouseRepository _warehouseRepository;
        private readonly IWmsOfficeRepository _officeRepository;
        private readonly IWmsCodeSequenceService _codeSequenceService;

        public WmsWarehouseService(
            IWmsWarehouseRepository warehouseRepository,
            IWmsOfficeRepository officeRepository,
            IWmsCodeSequenceService codeSequenceService)
        {
            _warehouseRepository = warehouseRepository;
            _officeRepository = officeRepository;
            _codeSequenceService = codeSequenceService;
        }

        /// <summary>
        /// Şirketin depolarını, ofis açıklamalarıyla birlikte sayfalayarak getirir.
        /// Sayfa sınırları WmsPagination'dan gelir; liste hiçbir zaman tamamı çekilmez.
        /// </summary>
        public async Task<PagedResult<WarehouseResponse>> GetPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            // Ofis açıklaması tek sorguda gelsin diye join yapılır; kod FK'sı (CompanyId, OfficeCode) üzerinden.
            var query = from w in _warehouseRepository.GetAll(tracking: false)
                        where w.CompanyId == request.CompanyId
                        join o in _officeRepository.GetAll(tracking: false)
                            on new { w.CompanyId, w.OfficeCode } equals new { o.CompanyId, o.OfficeCode } into offices
                        from o in offices.DefaultIfEmpty()
                        select new { Warehouse = w, OfficeDescription = o != null ? o.OfficeDescription : null };

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(r =>
                    r.Warehouse.WarehouseCode.ToLower().Contains(searchTerm) ||
                    r.Warehouse.WarehouseDescription.ToLower().Contains(searchTerm) ||
                    r.Warehouse.OfficeCode.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync(cancellationToken);

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "warehousedescription" => request.SortDescending
                    ? query.OrderByDescending(r => r.Warehouse.WarehouseDescription)
                    : query.OrderBy(r => r.Warehouse.WarehouseDescription),
                "officecode" => request.SortDescending
                    ? query.OrderByDescending(r => r.Warehouse.OfficeCode)
                    : query.OrderBy(r => r.Warehouse.OfficeCode),
                "warehousetypecode" => request.SortDescending
                    ? query.OrderByDescending(r => r.Warehouse.WarehouseTypeCode)
                    : query.OrderBy(r => r.Warehouse.WarehouseTypeCode),
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(r => r.Warehouse.CreatedDate)
                    : query.OrderBy(r => r.Warehouse.CreatedDate),
                _ => request.SortDescending
                    ? query.OrderByDescending(r => r.Warehouse.WarehouseCode)
                    : query.OrderBy(r => r.Warehouse.WarehouseCode)
            };

            var rows = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return PagedResult<WarehouseResponse>.Create(
                rows.Select(r => MapToResponse(r.Warehouse, r.OfficeDescription)).ToList(),
                pageNumber,
                pageSize,
                totalCount);
        }

        public async Task<WarehouseResponse> GetByIdAsync(Guid id)
        {
            var warehouse = await _warehouseRepository.GetByIdAsync(id);
            if (warehouse is null)
                throw WmsErrors.WmsWarehouseNotFound;

            return MapToResponse(warehouse, await GetOfficeDescriptionAsync(warehouse));
        }

        public async Task<WarehouseResponse> GetByCodeAsync(Guid companyId, string warehouseCode)
        {
            var warehouse = await _warehouseRepository.GetSingleAsync(
                w => w.CompanyId == companyId && w.WarehouseCode == warehouseCode, tracking: false);
            if (warehouse is null)
                throw WmsErrors.WmsWarehouseNotFound;

            return MapToResponse(warehouse, await GetOfficeDescriptionAsync(warehouse));
        }

        public async Task<WarehouseResponse> CreateAsync(CreateWarehouseRequest request, Guid userId)
        {
            await EnsureOfficeExistsAsync(request.CompanyId, request.OfficeCode);

            var warehouseCode = await BuildWarehouseCodeAsync(request.CompanyId, request.WarehouseTypeCode, userId);

            var now = DateTime.UtcNow;
            var warehouse = new WmsWarehouse
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                OfficeCode = request.OfficeCode,
                WarehouseCode = warehouseCode,
                WarehouseDescription = request.WarehouseDescription,
                WarehouseTypeCode = request.WarehouseTypeCode,
                IsDefault = request.IsDefault,
                IsActive = request.IsActive,
                UseShelf = true,  // veritabanında varsayılanı açık: raf takibi var
                CreatedUserId = userId,
                LastUpdatedUserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _warehouseRepository.AddAsync(warehouse);
            await _warehouseRepository.SaveChangesAsync();

            return MapToResponse(warehouse, await GetOfficeDescriptionAsync(warehouse));
        }

        public async Task UpdateAsync(Guid id, UpdateWarehouseRequest request, Guid userId)
        {
            var warehouse = await _warehouseRepository.GetByIdAsync(id);
            if (warehouse is null)
                throw WmsErrors.WmsWarehouseNotFound;

            await EnsureOfficeExistsAsync(warehouse.CompanyId, request.OfficeCode);

            warehouse.OfficeCode = request.OfficeCode;
            warehouse.WarehouseDescription = request.WarehouseDescription;
            warehouse.WarehouseTypeCode = request.WarehouseTypeCode;
            warehouse.IsDefault = request.IsDefault;
            warehouse.IsActive = request.IsActive;
            warehouse.LastUpdatedUserId = userId;
            warehouse.UpdatedDate = DateTime.UtcNow;

            _warehouseRepository.Update(warehouse);
            await _warehouseRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var warehouse = await _warehouseRepository.GetByIdAsync(id);
            if (warehouse is null)
                throw WmsErrors.WmsWarehouseNotFound;

            _warehouseRepository.Remove(warehouse);
            await _warehouseRepository.SaveChangesAsync();
        }

        /// <summary>
        /// Depo kodu: <c>1-{WarehouseTypeCode}-{sıra}</c> (ör. 1-1-1, 1-1-2). Sıra numarası şirket ve depo
        /// tipi başına WmsCodeSequences'ten kilitlenerek alınır; eşzamanlı çağrılar aynı kodu üretemez.
        /// Elle açılmış bir depoyla çakışırsa sıra ilerletilir (kod şirket içinde tekildir).
        /// </summary>
        private async Task<string> BuildWarehouseCodeAsync(Guid companyId, byte warehouseTypeCode, Guid userId)
        {
            var sequenceCode = "Warehouse-" + warehouseTypeCode.ToString(CultureInfo.InvariantCulture);

            while (true)
            {
                var next = await _codeSequenceService.NextNumberAsync(companyId, sequenceCode, userId);
                var candidate = string.Format(CultureInfo.InvariantCulture, "1-{0}-{1}", warehouseTypeCode, next);

                var duplicate = await _warehouseRepository.GetSingleAsync(
                    w => w.CompanyId == companyId && w.WarehouseCode == candidate, tracking: false);
                if (duplicate is null)
                    return candidate;
            }
        }

        /// <summary>Depo kodu FK'sı (CompanyId, OfficeCode) üzerinden kurulduğu için ofis önceden doğrulanır.</summary>
        private async Task EnsureOfficeExistsAsync(Guid companyId, string officeCode)
        {
            var office = await _officeRepository.GetSingleAsync(
                o => o.CompanyId == companyId && o.OfficeCode == officeCode, tracking: false);
            if (office is null)
                throw WmsErrors.WmsOfficeNotFound;
        }

        private async Task<string?> GetOfficeDescriptionAsync(WmsWarehouse warehouse)
        {
            var office = await _officeRepository.GetSingleAsync(
                o => o.CompanyId == warehouse.CompanyId && o.OfficeCode == warehouse.OfficeCode, tracking: false);
            return office?.OfficeDescription;
        }

        private static WarehouseResponse MapToResponse(WmsWarehouse warehouse, string? officeDescription) =>
            new(warehouse.Id,
                warehouse.CompanyId,
                warehouse.OfficeCode,
                officeDescription,
                warehouse.WarehouseCode,
                warehouse.WarehouseDescription,
                warehouse.WarehouseTypeCode,
                warehouse.IsDefault,
                warehouse.IsActive,
                warehouse.CreatedDate,
                warehouse.UpdatedDate);
    }
}
