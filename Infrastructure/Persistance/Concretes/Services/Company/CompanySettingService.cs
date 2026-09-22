using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Company;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class CompanySettingService : ICompanySettingService
    {
        private const int MaxValueLength = 2000;

        private readonly ICompanySettingCategoryRepository _categoryRepository;
        private readonly ICompanySettingDefinitionRepository _definitionRepository;
        private readonly ICompanySettingRepository _settingRepository;
        private readonly ICompanyRepository _companyRepository;

        public CompanySettingService(
            ICompanySettingCategoryRepository categoryRepository,
            ICompanySettingDefinitionRepository definitionRepository,
            ICompanySettingRepository settingRepository,
            ICompanyRepository companyRepository)
        {
            _categoryRepository = categoryRepository;
            _definitionRepository = definitionRepository;
            _settingRepository = settingRepository;
            _companyRepository = companyRepository;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // KATEGORİLER
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<CompanySettingCategoryResponse>> GetCategoriesAsync()
        {
            var items = await _categoryRepository
                .GetAll(tracking: false)
                .Select(x => new { Category = x, DefinitionCount = x.SettingDefinitions.Count })
                .OrderBy(x => x.Category.SortOrder)
                .ThenBy(x => x.Category.Name)
                .ToListAsync();

            return items.Select(x => MapToCategoryResponse(x.Category, x.DefinitionCount)).ToList();
        }

        /// <inheritdoc />
        public async Task<CompanySettingCategoryResponse> CreateCategoryAsync(CreateCompanySettingCategoryRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
                throw AppErrors.CompanySettingCategoryCodeRequired;

            var code = request.Code.Trim().ToLowerInvariant();
            var exists = await _categoryRepository
                .GetWhere(x => x.Code == code, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.CompanySettingCategoryCodeAlreadyExists;

            var entity = new CompanySettingCategory
            {
                Id = Guid.NewGuid(),
                Code = code,
                Name = request.Name.Trim(),
                Description = request.Description,
                SortOrder = request.SortOrder,
                IsActive = request.IsActive,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _categoryRepository.AddAsync(entity);
            await _categoryRepository.SaveChangesAsync();

            return MapToCategoryResponse(entity, 0);
        }

        /// <inheritdoc />
        public async Task UpdateCategoryAsync(Guid id, UpdateCompanySettingCategoryRequest request)
        {
            var entity = await _categoryRepository.GetByIdAsync(id)
                ?? throw AppErrors.CompanySettingCategoryNotFound;

            entity.Name = request.Name.Trim();
            entity.Description = request.Description;
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;

            _categoryRepository.Update(entity);
            await _categoryRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task DeleteCategoryAsync(Guid id)
        {
            var entity = await _categoryRepository.GetByIdAsync(id)
                ?? throw AppErrors.CompanySettingCategoryNotFound;

            var isInUse = await _definitionRepository
                .GetWhere(x => x.CategoryCode == entity.Code, tracking: false)
                .AnyAsync();

            if (isInUse)
                throw AppErrors.CompanySettingCategoryHasDefinitions;

            _categoryRepository.Remove(entity);
            await _categoryRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TANIMLAR
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<CompanySettingDefinitionResponse>> GetDefinitionsAsync(string? categoryCode)
        {
            var query = _definitionRepository.GetAll(tracking: false).Include(d => d.Category).AsQueryable();

            if (!string.IsNullOrWhiteSpace(categoryCode))
            {
                var code = categoryCode.Trim().ToLowerInvariant();
                query = query.Where(d => d.CategoryCode == code);
            }

            var items = await query
                .OrderBy(d => d.Category.SortOrder)
                .ThenBy(d => d.SortOrder)
                .ThenBy(d => d.DisplayName)
                .ToListAsync();

            return items.Select(MapToDefinitionResponse).ToList();
        }

        /// <inheritdoc />
        public async Task<CompanySettingDefinitionResponse> GetDefinitionAsync(string key)
        {
            var entity = await FindDefinitionAsync(key, tracking: false);
            return MapToDefinitionResponse(entity);
        }

        /// <inheritdoc />
        public async Task<CompanySettingDefinitionResponse> CreateDefinitionAsync(CreateCompanySettingDefinitionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Key))
                throw AppErrors.CompanySettingKeyRequired;

            var key = NormalizeKey(request.Key);
            var dataType = request.DataType?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!CompanySettingDataTypes.All.Contains(dataType))
                throw AppErrors.CompanySettingValueInvalid(key, $"veri tipi {string.Join(", ", CompanySettingDataTypes.All)} olmalıdır.");

            var exists = await _definitionRepository
                .GetWhere(d => d.Key == key, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.CompanySettingDefinitionAlreadyExists(key);

            var category = await FindCategoryAsync(request.CategoryCode);
            var (defaultValue, minValue, maxValue) = NormalizeDefinitionValues(
                key, dataType, request.DefaultValue, request.MinValue, request.MaxValue);

            var entity = new CompanySettingDefinition
            {
                Id = Guid.NewGuid(),
                Key = key,
                CategoryCode = category.Code,
                DisplayName = request.DisplayName.Trim(),
                Description = request.Description,
                DataType = dataType,
                InputType = ResolveInputType(request.InputType, dataType),
                IsRequired = request.IsRequired,
                Placeholder = request.Placeholder,
                DefaultValue = defaultValue,
                MinValue = minValue,
                MaxValue = maxValue,
                SortOrder = request.SortOrder,
                IsActive = request.IsActive,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _definitionRepository.AddAsync(entity);
            await _definitionRepository.SaveChangesAsync();

            entity.Category = category;
            return MapToDefinitionResponse(entity);
        }

        /// <inheritdoc />
        public async Task UpdateDefinitionAsync(string key, UpdateCompanySettingDefinitionRequest request)
        {
            var entity = await FindDefinitionAsync(key, tracking: true);
            var category = await FindCategoryAsync(request.CategoryCode);
            var (defaultValue, minValue, maxValue) = NormalizeDefinitionValues(
                entity.Key, entity.DataType, request.DefaultValue, request.MinValue, request.MaxValue);

            entity.CategoryCode = category.Code;
            entity.DisplayName = request.DisplayName.Trim();
            entity.Description = request.Description;
            entity.InputType = ResolveInputType(request.InputType, entity.DataType);
            entity.IsRequired = request.IsRequired;
            entity.Placeholder = request.Placeholder;
            entity.DefaultValue = defaultValue;
            entity.MinValue = minValue;
            entity.MaxValue = maxValue;
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;

            _definitionRepository.Update(entity);
            await _definitionRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task DeleteDefinitionAsync(string key)
        {
            // Şirket değerleri FK üzerinden cascade silinir.
            var entity = await FindDefinitionAsync(key, tracking: true);

            _definitionRepository.Remove(entity);
            await _definitionRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // ŞİRKET DEĞERLERİ
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<CompanySettingsResponse> GetByCompanyIdAsync(Guid companyId)
        {
            await EnsureCompanyExistsAsync(companyId);

            var definitions = await _definitionRepository
                .GetWhere(d => d.IsActive && d.Category.IsActive, tracking: false)
                .Include(d => d.Category)
                .ToListAsync();

            var values = await _settingRepository
                .GetWhere(s => s.CompanyId == companyId, tracking: false)
                .ToDictionaryAsync(s => s.CompanySettingDefinitionId);

            // Takipsiz sorguda her tanım kendi Category örneğini taşır; gruplama kod üzerinden yapılır.
            var categories = definitions
                .GroupBy(d => d.CategoryCode)
                .Select(g => (Category: g.First().Category, Definitions: g))
                .OrderBy(x => x.Category.SortOrder)
                .ThenBy(x => x.Category.Name)
                .Select(x => new CompanySettingGroupResponse(
                    x.Category.Code,
                    x.Category.Name,
                    x.Category.Description,
                    x.Category.SortOrder,
                    x.Definitions.OrderBy(d => d.SortOrder)
                        .ThenBy(d => d.DisplayName)
                        .Select(d => MapToFieldResponse(d, values.GetValueOrDefault(d.Id)))
                        .ToList()))
                .ToList();

            return new CompanySettingsResponse(companyId, categories);
        }

        /// <inheritdoc />
        public async Task<CompanySettingsResponse> UpdateByCompanyIdAsync(Guid companyId, UpdateCompanySettingsRequest request)
        {
            await EnsureCompanyExistsAsync(companyId);

            var keys = request.Settings.Select(s => NormalizeKey(s.Key)).Distinct().ToList();
            var definitions = await _definitionRepository
                .GetWhere(d => keys.Contains(d.Key), tracking: false)
                .ToDictionaryAsync(d => d.Key);

            var definitionIds = definitions.Values.Select(d => d.Id).ToList();
            var existing = await _settingRepository
                .GetWhere(s => s.CompanyId == companyId && definitionIds.Contains(s.CompanySettingDefinitionId))
                .ToDictionaryAsync(s => s.CompanySettingDefinitionId);

            foreach (var item in request.Settings)
            {
                var key = NormalizeKey(item.Key);
                var definition = definitions.GetValueOrDefault(key)
                    ?? throw AppErrors.CompanySettingDefinitionNotFound(key);

                var current = existing.GetValueOrDefault(definition.Id);

                if (string.IsNullOrWhiteSpace(item.Value))
                {
                    if (definition.IsRequired && string.IsNullOrWhiteSpace(definition.DefaultValue))
                        throw AppErrors.CompanySettingValueInvalid(key, "zorunlu alan boş bırakılamaz.");

                    if (current is not null)
                    {
                        _settingRepository.Remove(current);
                        existing.Remove(definition.Id);
                    }
                    continue;
                }

                var value = NormalizeValue(key, definition.DataType, item.Value, definition.MinValue, definition.MaxValue);

                if (current is null)
                {
                    current = new CompanySetting
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = companyId,
                        CompanySettingDefinitionId = definition.Id,
                        Value = value,
                        CreatedDate = DateTime.UtcNow,
                        UpdatedDate = DateTime.UtcNow
                    };
                    await _settingRepository.AddAsync(current);
                    existing[definition.Id] = current;
                }
                else if (current.Value != value)
                {
                    current.Value = value;
                    current.UpdatedDate = DateTime.UtcNow;
                }
            }

            await _settingRepository.SaveChangesAsync();

            return await GetByCompanyIdAsync(companyId);
        }

        /// <inheritdoc />
        public async Task<CompanySettingValues> GetValuesAsync(Guid companyId)
        {
            var rows = await _definitionRepository
                .GetWhere(d => d.IsActive, tracking: false)
                .Select(d => new
                {
                    d.Key,
                    d.DefaultValue,
                    Value = d.Settings
                        .Where(s => s.CompanyId == companyId)
                        .Select(s => s.Value)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                if (ResolveEffectiveValue(row.Value, row.DefaultValue) is { } value)
                    values[row.Key] = value;
            }

            return new CompanySettingValues(values);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task EnsureCompanyExistsAsync(Guid companyId)
        {
            var exists = await _companyRepository
                .GetWhere(c => c.Id == companyId, tracking: false)
                .AnyAsync();

            if (!exists)
                throw AppErrors.CompanyNotFound;
        }

        private async Task<CompanySettingCategory> FindCategoryAsync(string categoryCode)
        {
            var code = categoryCode?.Trim().ToLowerInvariant() ?? string.Empty;

            return await _categoryRepository
                .GetWhere(c => c.Code == code, tracking: false)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.CompanySettingCategoryNotFound;
        }

        private async Task<CompanySettingDefinition> FindDefinitionAsync(string key, bool tracking)
        {
            var normalized = NormalizeKey(key);

            return await _definitionRepository
                .GetWhere(d => d.Key == normalized, tracking)
                .Include(d => d.Category)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.CompanySettingDefinitionNotFound(normalized);
        }

        private static string NormalizeKey(string? key) => key?.Trim().ToLowerInvariant() ?? string.Empty;

        /// <summary>
        /// Tanımın sınırlarını ve varsayılanını doğrular: sınırlar yalnızca sayısal tiplerde anlamlıdır ve alt ≤ üst
        /// olmalı; varsayılan tipe ve sınırlara uymalı. Varsayılan saklanacak biçime çevrilir.
        /// </summary>
        private static (string? DefaultValue, string? MinValue, string? MaxValue) NormalizeDefinitionValues(
            string key, string dataType, string? defaultValue, string? minValue, string? maxValue)
        {
            var isNumeric = dataType is CompanySettingDataTypes.Int or CompanySettingDataTypes.Decimal;
            var min = isNumeric ? NullIfEmpty(minValue) : null;
            var max = isNumeric ? NullIfEmpty(maxValue) : null;

            if (min is not null)
                min = NormalizeValue(key, CompanySettingDataTypes.Decimal, min, null, null);
            if (max is not null)
                max = NormalizeValue(key, CompanySettingDataTypes.Decimal, max, null, null);
            if (TryParseBound(min) is { } lower && TryParseBound(max) is { } upper && lower > upper)
                throw AppErrors.CompanySettingValueInvalid(key, "alt sınır üst sınırdan büyük olamaz.");

            var normalizedDefault = NullIfEmpty(defaultValue) is { } raw ? NormalizeValue(key, dataType, raw, min, max) : null;
            return (normalizedDefault, min, max);
        }

        /// <summary>
        /// Değeri tanımdaki tipe göre doğrular ve saklanacak biçime çevirir (sayılar invariant, bool true/false,
        /// saat HH:mm). Sayısal tiplerde alt/üst sınır (dahil) kontrol edilir.
        /// </summary>
        private static string NormalizeValue(string key, string dataType, string rawValue, string? minValue, string? maxValue)
        {
            var value = rawValue.Trim();
            if (value.Length > MaxValueLength)
                throw AppErrors.CompanySettingValueInvalid(key, $"en fazla {MaxValueLength} karakter olabilir.");

            switch (dataType)
            {
                case CompanySettingDataTypes.Int:
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
                        throw AppErrors.CompanySettingValueInvalid(key, "tam sayı olmalıdır.");
                    EnsureInRange(key, intValue, minValue, maxValue);
                    return intValue.ToString(CultureInfo.InvariantCulture);

                case CompanySettingDataTypes.Decimal:
                    if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var decimalValue))
                        throw AppErrors.CompanySettingValueInvalid(key, "sayı olmalıdır (ondalık ayracı nokta).");
                    EnsureInRange(key, decimalValue, minValue, maxValue);
                    return decimalValue.ToString(CultureInfo.InvariantCulture);

                case CompanySettingDataTypes.Bool:
                    return value.ToLowerInvariant() switch
                    {
                        "true" or "1" => "true",
                        "false" or "0" => "false",
                        _ => throw AppErrors.CompanySettingValueInvalid(key, "true/false olmalıdır.")
                    };

                case CompanySettingDataTypes.Time:
                    // Panel saniyeli (HH:mm:ss) de gönderebilir; saklama dakika hassasiyetindedir.
                    if (!TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var time) || time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))
                        throw AppErrors.CompanySettingValueInvalid(key, "HH:mm biçiminde saat olmalıdır.");
                    return time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

                case CompanySettingDataTypes.String:
                    return value;

                default:
                    throw AppErrors.CompanySettingValueInvalid(key, $"tanımdaki veri tipi ({dataType}) desteklenmiyor; {string.Join(", ", CompanySettingDataTypes.All)} olmalıdır.");
            }
        }

        private static void EnsureInRange(string key, decimal value, string? minValue, string? maxValue)
        {
            if (TryParseBound(minValue) is { } min && value < min)
                throw AppErrors.CompanySettingValueInvalid(key, $"en az {minValue} olmalıdır.");
            if (TryParseBound(maxValue) is { } max && value > max)
                throw AppErrors.CompanySettingValueInvalid(key, $"en fazla {maxValue} olmalıdır.");
        }

        private static decimal? TryParseBound(string? bound) =>
            decimal.TryParse(bound, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

        private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string? ResolveEffectiveValue(string? value, string? defaultValue) =>
            NullIfEmpty(value) ?? NullIfEmpty(defaultValue);

        private static string ResolveInputType(string? inputType, string dataType) =>
            NullIfEmpty(inputType)?.ToLowerInvariant() ?? dataType switch
            {
                CompanySettingDataTypes.Int or CompanySettingDataTypes.Decimal => "number",
                CompanySettingDataTypes.Bool => "switch",
                CompanySettingDataTypes.Time => "time",
                _ => "text"
            };

        private static CompanySettingCategoryResponse MapToCategoryResponse(CompanySettingCategory c, int definitionCount) =>
            new(c.Id, c.Code, c.Name, c.Description, c.SortOrder, c.IsActive, definitionCount, c.CreatedDate, c.UpdatedDate);

        private static CompanySettingDefinitionResponse MapToDefinitionResponse(CompanySettingDefinition d) =>
            new(d.Id, d.Key, d.CategoryCode, d.Category?.Name ?? d.CategoryCode, d.DisplayName, d.Description,
                d.DataType, d.InputType, d.IsRequired, d.Placeholder, d.DefaultValue, d.MinValue, d.MaxValue,
                d.SortOrder, d.IsActive, d.CreatedDate, d.UpdatedDate);

        private static CompanySettingFieldResponse MapToFieldResponse(CompanySettingDefinition d, CompanySetting? setting) =>
            new(d.Id, d.Key, d.DisplayName, d.Description, d.DataType, d.InputType, d.IsRequired, d.Placeholder,
                d.DefaultValue, d.MinValue, d.MaxValue, d.SortOrder,
                setting?.Value,
                ResolveEffectiveValue(setting?.Value, d.DefaultValue),
                setting?.UpdatedDate);
    }
}
