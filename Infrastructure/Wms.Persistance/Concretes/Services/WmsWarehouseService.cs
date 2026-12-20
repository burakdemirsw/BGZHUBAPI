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
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;

namespace Wms.Persistance.Concretes.Services
{
    public class WmsWarehouseService : IWmsWarehouseService
    {
        private readonly IWmsWarehouseRepository _warehouseRepository;
        private readonly IWmsOfficeRepository _officeRepository;
        private readonly IWmsCodeSequenceService _codeSequenceService;
        private readonly IWmsDescriptionService _descriptions;

        public WmsWarehouseService(
            IWmsWarehouseRepository warehouseRepository,
            IWmsOfficeRepository officeRepository,
            IWmsCodeSequenceService codeSequenceService,
            IWmsDescriptionService descriptions)
        {
            _warehouseRepository = warehouseRepository;
            _officeRepository = officeRepository;
            _codeSequenceService = codeSequenceService;
            _descriptions = descriptions;
        }

        /// <summary>
        /// Şirketin depolarını, adları (dillere göre) ve ofis adıyla birlikte sayfalayarak getirir. Arama kodda ve her dildeki
        /// adda çalışır, ada göre sıralama TR adıyladır. Sayfa sınırları WmsPagination'dan gelir; liste hiçbir zaman tamamı çekilmez.
        /// </summary>
        public async Task<PagedResult<WarehouseResponse>> GetPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            // Ada göre sıralama TR adıyla yapılır; adlar sayfa okunduktan sonra bütün dilleriyle gelir.
            var names = _descriptions.Query<WmsWarehouseDesc>();
            var query = from w in _warehouseRepository.GetAll(tracking: false)
                        where w.CompanyId == request.CompanyId
                        select new
                        {
                            Warehouse = w,
                            Name = names.Where(d => d.CompanyId == w.CompanyId && d.WarehouseCode == w.WarehouseCode && d.LangCode == WmsDefaults.LangCode)
                                .Select(d => d.WarehouseDescription)
                                .FirstOrDefault()
                        };

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(r =>
                    r.Warehouse.WarehouseCode.ToLower().Contains(searchTerm) ||
                    names.Any(d => d.CompanyId == r.Warehouse.CompanyId && d.WarehouseCode == r.Warehouse.WarehouseCode
                                   && d.WarehouseDescription.ToLower().Contains(searchTerm)) ||
                    r.Warehouse.OfficeCode.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync(cancellationToken);

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "warehousedescription" => request.SortDescending
                    ? query.OrderByDescending(r => r.Name)
                    : query.OrderBy(r => r.Name),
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

            var warehouses = rows.Select(r => r.Warehouse).ToList();
            var warehouseNames = await _descriptions.GetAsync<WmsWarehouseDesc, string>(request.CompanyId, warehouses.Select(w => w.WarehouseCode), cancellationToken);
            var officeNames = await _descriptions.GetAsync<WmsOfficeDesc, string>(request.CompanyId, warehouses.Select(w => w.OfficeCode), cancellationToken);
            return PagedResult<WarehouseResponse>.Create(
                warehouses.Select(w => MapToResponse(w, warehouseNames, officeNames)).ToList(),
                pageNumber,
                pageSize,
                totalCount);
        }

        public async Task<WarehouseResponse> GetByIdAsync(Guid id)
        {
            var warehouse = await _warehouseRepository.GetByIdAsync(id);
            if (warehouse is null)
                throw WmsErrors.WmsWarehouseNotFound;

            return await MapToResponseAsync(warehouse);
        }

        public async Task<WarehouseResponse> GetByCodeAsync(Guid companyId, string warehouseCode)
        {
            var warehouse = await _warehouseRepository.GetSingleAsync(
                w => w.CompanyId == companyId && w.WarehouseCode == warehouseCode, tracking: false);
            if (warehouse is null)
                throw WmsErrors.WmsWarehouseNotFound;

            return await MapToResponseAsync(warehouse);
        }

        /// <summary>Depoyu ve adlarını tek işlemde yazar (TR adı zorunlu); ad tablosu depo koduna bağlı olduğundan önce depo yazılır.</summary>
        public async Task<WarehouseResponse> CreateAsync(CreateWarehouseRequest request, Guid userId)
        {
            await EnsureOfficeExistsAsync(request.CompanyId, request.OfficeCode);

            var warehouseCode = await BuildWarehouseCodeAsync(request.CompanyId, request.WarehouseTypeCode, userId);

            WmsWarehouse? warehouse = null;
            await _descriptions.InTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;
                warehouse = new WmsWarehouse
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    OfficeCode = request.OfficeCode,
                    WarehouseCode = warehouseCode,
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
                await _descriptions.StageAsync<WmsWarehouseDesc, string>(warehouse.CompanyId, warehouse.WarehouseCode, request.Descriptions ?? [], userId, ct);
            });

            return await MapToResponseAsync(warehouse!);
        }

        public async Task UpdateAsync(Guid id, UpdateWarehouseRequest request, Guid userId)
        {
            var warehouse = await _warehouseRepository.GetByIdAsync(id);
            if (warehouse is null)
                throw WmsErrors.WmsWarehouseNotFound;

            await EnsureOfficeExistsAsync(warehouse.CompanyId, request.OfficeCode);

            warehouse.OfficeCode = request.OfficeCode;
            warehouse.WarehouseTypeCode = request.WarehouseTypeCode;
            warehouse.IsDefault = request.IsDefault;
            warehouse.IsActive = request.IsActive;
            warehouse.LastUpdatedUserId = userId;
            warehouse.UpdatedDate = DateTime.UtcNow;

            // Descriptions verilmezse adlar değişmez.
            await _descriptions.StageAsync<WmsWarehouseDesc, string>(warehouse.CompanyId, warehouse.WarehouseCode, request.Descriptions, userId);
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

        private async Task<WarehouseResponse> MapToResponseAsync(WmsWarehouse warehouse) =>
            MapToResponse(warehouse,
                await _descriptions.GetAsync<WmsWarehouseDesc, string>(warehouse.CompanyId, [warehouse.WarehouseCode]),
                await _descriptions.GetAsync<WmsOfficeDesc, string>(warehouse.CompanyId, [warehouse.OfficeCode]));

        private static WarehouseResponse MapToResponse(WmsWarehouse warehouse,
            IReadOnlyDictionary<string, IReadOnlyList<WmsDescriptionItem>> warehouseNames,
            IReadOnlyDictionary<string, IReadOnlyList<WmsDescriptionItem>> officeNames)
        {
            var descriptions = warehouseNames.GetValueOrDefault(warehouse.WarehouseCode) ?? [];
            return new(warehouse.Id,
                warehouse.CompanyId,
                warehouse.OfficeCode,
                WmsDescriptionNames.Default(officeNames.GetValueOrDefault(warehouse.OfficeCode)),
                warehouse.WarehouseCode,
                WmsDescriptionNames.Default(descriptions),
                descriptions,
                warehouse.WarehouseTypeCode,
                warehouse.IsDefault,
                warehouse.IsActive,
                warehouse.CreatedDate,
                warehouse.UpdatedDate);
        }
    }
}
