using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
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

        public WmsWarehouseService(IWmsWarehouseRepository warehouseRepository, IWmsOfficeRepository officeRepository)
        {
            _warehouseRepository = warehouseRepository;
            _officeRepository = officeRepository;
        }

        /// <summary>Şirketin tüm depolarını, ofis açıklamalarıyla birlikte getirir.</summary>
        public async Task<List<WarehouseResponse>> GetByCompanyIdAsync(Guid companyId)
        {
            // Ofis açıklaması tek sorguda gelsin diye join yapılır; kod FK'sı (CompanyId, OfficeCode) üzerinden.
            var query = from w in _warehouseRepository.GetAll(tracking: false)
                        where w.CompanyId == companyId
                        join o in _officeRepository.GetAll(tracking: false)
                            on new { w.CompanyId, w.OfficeCode } equals new { o.CompanyId, o.OfficeCode } into offices
                        from o in offices.DefaultIfEmpty()
                        orderby w.WarehouseCode
                        select new { Warehouse = w, OfficeDescription = o != null ? o.OfficeDescription : null };

            var rows = await query.ToListAsync();
            return rows.Select(r => MapToResponse(r.Warehouse, r.OfficeDescription)).ToList();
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

        public async Task<WarehouseResponse> CreateAsync(CreateWarehouseRequest request, Guid? userId)
        {
            await EnsureOfficeExistsAsync(request.CompanyId, request.OfficeCode);

            var duplicate = await _warehouseRepository.GetSingleAsync(
                w => w.CompanyId == request.CompanyId && w.WarehouseCode == request.WarehouseCode, tracking: false);
            if (duplicate is not null)
                throw WmsErrors.WarehouseCodeAlreadyExists;

            var now = DateTime.UtcNow;
            var warehouse = new WmsWarehouse
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                OfficeCode = request.OfficeCode,
                WarehouseCode = request.WarehouseCode,
                WarehouseDescription = request.WarehouseDescription,
                WarehouseTypeCode = request.WarehouseTypeCode,
                IsDefault = request.IsDefault,
                IsActive = request.IsActive,
                CreatedUserId = userId,
                LastUpdatedUserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _warehouseRepository.AddAsync(warehouse);
            await _warehouseRepository.SaveChangesAsync();

            return MapToResponse(warehouse, await GetOfficeDescriptionAsync(warehouse));
        }

        public async Task UpdateAsync(Guid id, UpdateWarehouseRequest request, Guid? userId)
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
