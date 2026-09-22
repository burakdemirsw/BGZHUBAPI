using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Common;
using Application.Services.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Repositories;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// Şirket + extension bazlı sipariş aktarım ayarları. Belge kodları (süreç, tür, ofis/depo, para birimi),
    /// müşteri tipi ve müşteri eşleştirme kuralları tablodan çözülür; tabloda satır yoksa veya alan boşsa
    /// appsettings → "WmsOrderSync" değerleri kullanılır. Sevkiyat yöntemi, KDV, kod tablosu otomatik açma
    /// ve aktarım filtreleri tablo bazında tutulmaz; senkron penceresi (InitialLookbackDays, OverlapMinutes, MaxOrdersPerRun,
    /// IntervalMinutes) dbo.BackgroundJobSettings'ten (WMS_ORDER_SYNC), yoksa appsettings/sabit varsayılandan gelir.
    ///
    /// Entity CRUD'u repository üzerinden yapılır; kod tablosu doğrulamaları (süreç, tür, ofis, depo, döviz…)
    /// tek tek repository enjekte etmemek için doğrudan <see cref="WmsDbContext"/> üzerinden okunur —
    /// hepsi salt okuma varlık kontrolüdür.
    /// </summary>
    public sealed class WmsOrderImportSettingService : IWmsOrderImportSettingService
    {
        // Hiç ayar satırı yokken geçerli olan davranış; tablodaki DEFAULT değerleriyle birebir aynıdır.
        private const bool DefaultIsNewCustomerPerOrder = false;
        private const bool DefaultIsMatchCustomer = true;

        // Tabloda tutulmayan davranışların sabit varsayılanları.
        private const bool DefaultIsUpdateCustomerFromSource = true;
        private const bool DefaultIsShippingFeeAsLine = true;
        private const bool DefaultIsCreateMissing = true;
        private const bool DefaultIsUpdateExistingOrders = true;
        private const bool DefaultIsSkipCancelledOrders = false;

        private readonly IWmsOrderImportSettingRepository _settingRepository;
        private readonly WmsDbContext _context;
        private readonly IBackgroundJobService _backgroundJobService;
        private readonly WmsOrderSyncOptions _defaultOptions;

        // appsettings + dbo.BackgroundJobSettings (WMS_ORDER_SYNC) birleşimi; scope boyunca bir kez çözülür.
        private WmsOrderSyncOptions? _options;

        public WmsOrderImportSettingService(
            IWmsOrderImportSettingRepository settingRepository,
            WmsDbContext context,
            IBackgroundJobService backgroundJobService,
            IOptions<WmsOrderSyncOptions> options)
        {
            _settingRepository = settingRepository;
            _context = context;
            _backgroundJobService = backgroundJobService;
            _defaultOptions = options.Value;
        }

        /// <inheritdoc />
        public async Task<WmsResolvedOrderImportSettings> ResolveAsync(Guid companyId, string? extensionCode, CancellationToken cancellationToken = default)
        {
            var options = _options ??= await _backgroundJobService.BindSettingsAsync(BackgroundJobCodes.WmsOrderSync, _defaultOptions, cancellationToken);
            var rows = await _settingRepository
                .GetWhere(x => x.CompanyId == companyId && x.IsActive, tracking: false)
                .ToListAsync(cancellationToken);

            // Ayardaki kod ExtensionDefinitions'taki yazımıyla ("İkas") durur; aktarım sadeleştirilmiş
            // kodla ("ikas") sorar. Karşılaştırma iki tarafı da sadeleştirerek yapılır.
            var normalized = extensionCode is null ? null : WmsImportText.NormalizeProvider(extensionCode);
            var extensionRow = normalized is null
                ? null
                : rows.FirstOrDefault(x => x.ExtensionCode is not null && WmsImportText.NormalizeProvider(x.ExtensionCode) == normalized);
            var companyRow = rows.FirstOrDefault(x => x.ExtensionCode is null);

            // Boolean alanlar satır bazındadır: mağazanın kendi satırı varsa onun değerleri geçerlidir,
            // yoksa şirket satırı, o da yoksa tablo varsayılanı.
            var flags = extensionRow ?? companyRow;

            T Pick<T>(Func<WmsOrderImportSetting, T?> selector, T fallback) where T : struct
                => (extensionRow is null ? null : selector(extensionRow))
                   ?? (companyRow is null ? null : selector(companyRow))
                   ?? fallback;

            string? PickText(Func<WmsOrderImportSetting, string?> selector)
                => (extensionRow is null ? null : WmsImportText.Trim(selector(extensionRow)))
                   ?? (companyRow is null ? null : WmsImportText.Trim(selector(companyRow)));

            return new WmsResolvedOrderImportSettings(
                CompanyId: companyId,
                ExtensionCode: extensionRow?.ExtensionCode ?? extensionCode,
                ProcessCode: (PickText(x => x.ProcessCode) ?? options.DefaultProcessCode).ToUpperInvariant(),
                OrderTypeCode: Pick(x => x.OrderTypeCode, options.DefaultOrderTypeCode),
                OfficeCode: PickText(x => x.OfficeCode),
                WarehouseCode: PickText(x => x.WarehouseCode),
                CustomerTypeCode: Pick(x => x.CustomerTypeCode, (byte)WmsCustomerTypeCode.RetailCustomer),
                IsNewCustomerPerOrder: flags?.IsNewCustomerPerOrder ?? DefaultIsNewCustomerPerOrder,
                IsMatchCustomerByExternalId: flags?.IsMatchCustomerByExternalId ?? DefaultIsMatchCustomer,
                IsMatchCustomerByEmail: flags?.IsMatchCustomerByEmail ?? DefaultIsMatchCustomer,
                DefaultCurrencyCode: (PickText(x => x.DefaultCurrencyCode) ?? WmsDefaults.LocalCurrencyCode).ToUpperInvariant(),

                // Aşağıdakiler tabloda tutulmuyor: appsettings ve sabit varsayılanlar.
                ShipmentMethodCode: WmsDefaults.ShipmentMethodCargo,
                IsMatchCustomerByPhone: DefaultIsMatchCustomer,
                IsUpdateCustomerFromSource: DefaultIsUpdateCustomerFromSource,
                DefaultVatRate: options.DefaultVatRate,
                ShippingFeeVatRate: options.ShippingFeeVatRate,
                IsShippingFeeAsLine: DefaultIsShippingFeeAsLine,
                ShippingFeeItemCode: WmsDefaults.ShippingFeeItemCode,
                DefaultCountryCode: options.DefaultCountryCode.ToUpperInvariant(),
                IsCreateMissingGeography: DefaultIsCreateMissing,
                IsCreateMissingItem: DefaultIsCreateMissing,
                IsCreateMissingMapping: DefaultIsCreateMissing,
                DefaultOrderStatusCode: (byte)Wms.Domain.Enums.WmsOrderStatus.New,
                IsUpdateExistingOrders: DefaultIsUpdateExistingOrders,
                IsSkipCancelledOrders: DefaultIsSkipCancelledOrders,
                MinOrderDate: null,
                InitialLookbackDays: options.InitialLookbackDays,
                OverlapMinutes: options.OverlapMinutes,
                MaxOrdersPerRun: options.MaxOrdersPerRun,
                SyncIntervalMinutes: options.IntervalMinutes);
        }

        /// <inheritdoc />
        public async Task<PagedResult<WmsOrderImportSettingResponse>> GetPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            var query = _settingRepository.GetWhere(x => x.CompanyId == request.CompanyId, tracking: false);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x =>
                    (x.ExtensionCode != null && x.ExtensionCode.ToLower().Contains(searchTerm)) ||
                    (x.ProcessCode != null && x.ProcessCode.ToLower().Contains(searchTerm)) ||
                    (x.OfficeCode != null && x.OfficeCode.ToLower().Contains(searchTerm)) ||
                    (x.WarehouseCode != null && x.WarehouseCode.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync(cancellationToken);

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "processcode" => request.SortDescending ? query.OrderByDescending(x => x.ProcessCode) : query.OrderBy(x => x.ProcessCode),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => request.SortDescending ? query.OrderByDescending(x => x.ExtensionCode) : query.OrderBy(x => x.ExtensionCode)
            };

            var rows = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return PagedResult<WmsOrderImportSettingResponse>.Create(
                rows.Select(MapToResponse).ToList(), pageNumber, pageSize, totalCount);
        }

        /// <inheritdoc />
        public async Task<WmsOrderImportSettingResponse> GetByIdAsync(Guid id)
        {
            var entity = await _settingRepository.GetByIdAsync(id)
                ?? throw WmsErrors.WmsOrderImportSettingNotFound;

            return MapToResponse(entity);
        }

        /// <inheritdoc />
        public async Task<WmsOrderImportSettingResponse> CreateAsync(CreateWmsOrderImportSettingRequest request, Guid userId)
        {
            ArgumentNullException.ThrowIfNull(request);

            var extensionCode = await ResolveExtensionCodeAsync(request.ExtensionCode);
            var duplicate = await _settingRepository.GetSingleAsync(
                x => x.CompanyId == request.CompanyId && x.ExtensionCode == extensionCode, tracking: false);
            if (duplicate is not null)
                throw WmsErrors.WmsOrderImportSettingAlreadyExists;

            var now = DateTime.UtcNow;
            var entity = new WmsOrderImportSetting
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                ExtensionCode = extensionCode,
                CreatedUserId = userId,
                LastUpdatedUserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };

            await ApplyAsync(entity, new UpdateWmsOrderImportSettingRequest(
                request.IsActive, request.ProcessCode, request.OrderTypeCode, request.OfficeCode, request.WarehouseCode,
                request.CustomerTypeCode, request.IsNewCustomerPerOrder,
                request.IsMatchCustomerByExternalId, request.IsMatchCustomerByEmail,
                request.DefaultCurrencyCode), userId);

            await _settingRepository.AddAsync(entity);
            await _settingRepository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        /// <inheritdoc />
        public async Task UpdateAsync(Guid id, UpdateWmsOrderImportSettingRequest request, Guid userId)
        {
            ArgumentNullException.ThrowIfNull(request);

            var entity = await _settingRepository.GetByIdAsync(id)
                ?? throw WmsErrors.WmsOrderImportSettingNotFound;

            await ApplyAsync(entity, request, userId);

            _settingRepository.Update(entity);
            await _settingRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id)
        {
            var entity = await _settingRepository.GetByIdAsync(id)
                ?? throw WmsErrors.WmsOrderImportSettingNotFound;

            _settingRepository.Remove(entity);
            await _settingRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // DOĞRULAMA
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task ApplyAsync(WmsOrderImportSetting entity, UpdateWmsOrderImportSettingRequest request, Guid userId)
        {
            var processCode = WmsImportText.Trim(request.ProcessCode)?.ToUpperInvariant();
            if (processCode is not null && !await _context.Set<WmsProcess>().AnyAsync(x => x.ProcessCode == processCode && x.IsActive))
                throw WmsErrors.OrderImportInvalidRequest($"Süreç kodu WmsProcess'te tanımlı değil: {processCode}");

            if (request.OrderTypeCode is { } orderTypeCode && !await _context.Set<WmsOrderType>().AnyAsync(x => x.OrderTypeCode == orderTypeCode && x.IsActive))
                throw WmsErrors.OrderImportInvalidRequest($"Sipariş türü WmsOrderType'ta tanımlı değil: {orderTypeCode}");

            var officeCode = WmsImportText.Trim(request.OfficeCode);
            if (officeCode is not null && !await _context.Set<WmsOffice>().AnyAsync(x => x.CompanyId == entity.CompanyId && x.OfficeCode == officeCode && x.IsActive))
                throw WmsErrors.WmsOfficeNotFound;

            var warehouseCode = WmsImportText.Trim(request.WarehouseCode);
            if (warehouseCode is not null)
            {
                var warehouse = await _context.Set<WmsWarehouse>().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CompanyId == entity.CompanyId && x.WarehouseCode == warehouseCode && x.IsActive)
                    ?? throw WmsErrors.WmsWarehouseNotFound;

                // Belge ofisi ile deposu aynı satırdan gelmelidir; ofis verilmediyse deponunki yazılır.
                if (officeCode is null)
                    officeCode = warehouse.OfficeCode;
                else if (!string.Equals(officeCode, warehouse.OfficeCode, StringComparison.OrdinalIgnoreCase))
                    throw WmsErrors.OrderImportInvalidRequest($"Depo '{warehouseCode}' '{warehouse.OfficeCode}' ofisine bağlı; ofis kodu uyuşmuyor.");
            }

            if (request.CustomerTypeCode is { } customerTypeCode && !await _context.Set<WmsCustomerType>().AnyAsync(x => x.CustomerTypeCode == customerTypeCode))
                throw WmsErrors.OrderImportInvalidRequest($"Müşteri tipi WmsCustomerType'ta tanımlı değil: {customerTypeCode}");

            var currencyCode = WmsImportText.Trim(request.DefaultCurrencyCode)?.ToUpperInvariant();
            if (currencyCode is not null && !await _context.Set<WmsCurrency>().AnyAsync(x => x.CurrencyCode == currencyCode && x.IsActive))
                throw WmsErrors.OrderImportInvalidRequest($"Döviz kodu WmsCurrency'de tanımlı değil: {currencyCode}");

            entity.IsActive = request.IsActive;
            entity.ProcessCode = processCode;
            entity.OrderTypeCode = request.OrderTypeCode;
            entity.OfficeCode = officeCode;
            entity.WarehouseCode = warehouseCode;
            entity.CustomerTypeCode = request.CustomerTypeCode;
            entity.IsNewCustomerPerOrder = request.IsNewCustomerPerOrder;
            entity.IsMatchCustomerByExternalId = request.IsMatchCustomerByExternalId;
            entity.IsMatchCustomerByEmail = request.IsMatchCustomerByEmail;
            entity.DefaultCurrencyCode = currencyCode;
            entity.LastUpdatedUserId = userId;
            entity.UpdatedDate = DateTime.UtcNow;
        }

        /// <summary>
        /// İstekteki extension kodunu ExtensionDefinitions'taki yazımına çevirir (FK hedefi odur).
        /// Boş gelirse satır şirket geneli varsayılanıdır.
        /// </summary>
        private async Task<string?> ResolveExtensionCodeAsync(string? extensionCode)
        {
            var requested = WmsImportText.Trim(extensionCode);
            if (requested is null)
                return null;

            var normalized = WmsImportText.NormalizeProvider(requested);
            var codes = await _context.ExtensionDefinitions.AsNoTracking().Select(x => x.Code).ToListAsync();
            return codes.FirstOrDefault(code => WmsImportText.NormalizeProvider(code) == normalized)
                ?? throw WmsErrors.OrderImportExtensionNotEnabled(requested);
        }

        private static WmsOrderImportSettingResponse MapToResponse(WmsOrderImportSetting entity) => new(
            entity.Id,
            entity.CompanyId,
            entity.ExtensionCode,
            entity.IsActive,
            entity.ProcessCode,
            entity.OrderTypeCode,
            entity.OfficeCode,
            entity.WarehouseCode,
            entity.CustomerTypeCode,
            entity.IsNewCustomerPerOrder,
            entity.IsMatchCustomerByExternalId,
            entity.IsMatchCustomerByEmail,
            entity.DefaultCurrencyCode,
            entity.CreatedDate,
            entity.UpdatedDate);
    }
}
