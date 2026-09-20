using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Setting;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services
{
    /// <summary>
    /// WMS ayarlarının okuma/yazma servisi. Ayarın kendisi (anahtar, tip, varsayılan, sınırlar)
    /// veritabanındadır; burada yalnızca tanıma göre doğrulama ve değer çözümleme yapılır.
    ///
    /// Kategori + tanım + seçenek + şirket değeri tek ekranda birlikte döndüğü için okuma tek
    /// bağlam üzerinden yapılır; her tablo için ayrı repository enjekte edilmez.
    /// </summary>
    public sealed class WmsSettingService : IWmsSettingService
    {
        private readonly WmsDbContext _context;
        private readonly IWmsSystemUserProvider _systemUserProvider;

        public WmsSettingService(WmsDbContext context, IWmsSystemUserProvider systemUserProvider)
        {
            _context = context;
            _systemUserProvider = systemUserProvider;
        }

        /// <inheritdoc />
        public async Task<PagedResult<WmsSettingCategoryResponse>> GetPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            var categories = await (from c in _context.Set<WmsSettingCategory>().AsNoTracking()
                                    join d in _context.Set<WmsSettingCategoryDesc>().AsNoTracking()
                                        on c.CategoryCode equals d.CategoryCode into descriptions
                                    from d in descriptions.Where(x => x.LangCode == WmsDefaults.LangCode).DefaultIfEmpty()
                                    where c.IsActive
                                    select new
                                    {
                                        c.CategoryCode,
                                        c.ModuleCode,
                                        c.SortOrder,
                                        Description = d != null ? d.CategoryDescription : c.CategoryCode
                                    }).ToListAsync(cancellationToken);

            // Arama kategori adında da, kategorinin altındaki ayar anahtarlarında da çalışır:
            // kullanıcı aradığı ayarın hangi kategoride olduğunu bilmek zorunda kalmasın.
            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                var matchedCategoryCodes = await _context.Set<WmsSettingDefinition>().AsNoTracking()
                    .Where(x => x.IsActive &&
                                (x.SettingKey.ToLower().Contains(searchTerm) || x.DisplayName.ToLower().Contains(searchTerm)))
                    .Select(x => x.CategoryCode)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                categories = categories
                    .Where(c => c.CategoryCode.ToLowerInvariant().Contains(searchTerm) ||
                                c.Description.ToLowerInvariant().Contains(searchTerm) ||
                                matchedCategoryCodes.Contains(c.CategoryCode))
                    .ToList();
            }

            var totalCount = categories.Count;

            categories = (request.SortBy?.ToLowerInvariant() switch
            {
                "categorycode" => request.SortDescending
                    ? categories.OrderByDescending(c => c.CategoryCode)
                    : categories.OrderBy(c => c.CategoryCode),
                "categorydescription" => request.SortDescending
                    ? categories.OrderByDescending(c => c.Description)
                    : categories.OrderBy(c => c.Description),
                _ => request.SortDescending
                    ? categories.OrderByDescending(c => c.SortOrder).ThenByDescending(c => c.CategoryCode)
                    : categories.OrderBy(c => c.SortOrder).ThenBy(c => c.CategoryCode)
            })
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            // Tanım, seçenek ve değerler yalnızca sayfadaki kategoriler için okunur.
            var pageCategoryCodes = categories.Select(c => c.CategoryCode).ToList();

            var definitions = await _context.Set<WmsSettingDefinition>().AsNoTracking()
                .Where(x => x.IsActive && pageCategoryCodes.Contains(x.CategoryCode))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.SettingKey)
                .ToListAsync(cancellationToken);

            var definitionKeys = definitions.Select(d => d.SettingKey).ToList();

            var options = await _context.Set<WmsSettingDefinitionOption>().AsNoTracking()
                .Where(x => x.IsActive && definitionKeys.Contains(x.SettingKey))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.OptionValue)
                .ToListAsync(cancellationToken);

            var values = await _context.Set<WmsCompanySetting>().AsNoTracking()
                .Where(x => x.CompanyId == request.CompanyId && definitionKeys.Contains(x.SettingKey))
                .ToDictionaryAsync(x => x.SettingKey, x => x.Value, cancellationToken);

            var items = categories.Select(category => new WmsSettingCategoryResponse(
                category.CategoryCode,
                category.ModuleCode,
                category.Description,
                category.SortOrder,
                definitions
                    .Where(d => d.CategoryCode == category.CategoryCode)
                    .Select(d => MapToResponse(d, values.GetValueOrDefault(d.SettingKey), options))
                    .ToList())).ToList();

            return PagedResult<WmsSettingCategoryResponse>.Create(items, pageNumber, pageSize, totalCount);
        }

        /// <inheritdoc />
        public async Task<string?> GetValueAsync(Guid companyId, string settingKey, CancellationToken cancellationToken = default)
        {
            var values = await GetValuesAsync(companyId, [settingKey], cancellationToken);
            return values.GetValueOrDefault(settingKey);
        }

        /// <inheritdoc />
        public async Task<Dictionary<string, string?>> GetValuesAsync(Guid companyId, IReadOnlyCollection<string> settingKeys, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(settingKeys);
            if (settingKeys.Count == 0)
                return [];

            var keys = settingKeys.Select(k => k.Trim()).Distinct().ToList();

            var definitions = await _context.Set<WmsSettingDefinition>().AsNoTracking()
                .Where(x => keys.Contains(x.SettingKey) && x.IsActive)
                .ToDictionaryAsync(x => x.SettingKey, x => x.DefaultValue, cancellationToken);

            var values = await _context.Set<WmsCompanySetting>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && keys.Contains(x.SettingKey))
                .ToDictionaryAsync(x => x.SettingKey, x => x.Value, cancellationToken);

            return keys.ToDictionary(
                key => key,
                key => values.TryGetValue(key, out var value) ? value : definitions.GetValueOrDefault(key));
        }

        /// <inheritdoc />
        public async Task<WmsSettingResponse> UpsertAsync(UpsertWmsCompanySettingRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var ownerId = await _systemUserProvider.ResolveAsync(userId, cancellationToken);
            var settingKey = request.SettingKey?.Trim()
                ?? throw WmsErrors.WmsSettingDefinitionNotFound;

            var definition = await _context.Set<WmsSettingDefinition>().AsNoTracking()
                .FirstOrDefaultAsync(x => x.SettingKey == settingKey && x.IsActive, cancellationToken)
                ?? throw WmsErrors.WmsSettingDefinitionNotFound;

            var options = await _context.Set<WmsSettingDefinitionOption>().AsNoTracking()
                .Where(x => x.SettingKey == settingKey && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ToListAsync(cancellationToken);

            var value = string.IsNullOrWhiteSpace(request.Value) ? null : request.Value.Trim();
            var existing = await _context.Set<WmsCompanySetting>()
                .FirstOrDefaultAsync(x => x.CompanyId == request.CompanyId && x.SettingKey == settingKey, cancellationToken);

            if (value is null)
            {
                // Değer temizlendi: şirket satırı kalkar, ayar tanımdaki varsayılana döner.
                if (definition.IsRequired && definition.DefaultValue is null)
                    throw WmsErrors.WmsSettingValueInvalid(settingKey, "Bu ayar zorunlu ve varsayılanı yok; boş bırakılamaz.");

                if (existing is not null)
                {
                    _context.Remove(existing);
                    await _context.SaveChangesAsync(cancellationToken);
                }

                return MapToResponse(definition, null, options);
            }

            Validate(definition, options, value);

            var now = DateTime.UtcNow;
            if (existing is null)
            {
                existing = new WmsCompanySetting
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    SettingKey = settingKey,
                    CreatedUserId = ownerId,
                    CreatedDate = now
                };
                _context.Add(existing);
            }

            existing.Value = value;
            existing.LastUpdatedUserId = ownerId;
            existing.UpdatedDate = now;
            await _context.SaveChangesAsync(cancellationToken);

            return MapToResponse(definition, value, options);
        }

        /// <summary>Değeri tanımdaki tipe, sınırlara, kalıba ve seçenek listesine göre doğrular.</summary>
        private static void Validate(WmsSettingDefinition definition, List<WmsSettingDefinitionOption> options, string value)
        {
            switch (definition.DataType.ToLowerInvariant())
            {
                case "bool":
                    if (!bool.TryParse(value, out _))
                        throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey, "Değer true/false olmalıdır.");
                    break;

                case "int":
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
                        throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey, "Değer tam sayı olmalıdır.");
                    ValidateRange(definition, intValue);
                    break;

                case "decimal":
                    if (!decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue))
                        throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey, "Değer sayı olmalıdır.");
                    ValidateRange(definition, decimalValue);
                    break;

                case "date":
                    if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out _))
                        throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey, "Değer tarih olmalıdır (ISO 8601).");
                    break;

                case "select":
                    if (options.Count > 0 && !options.Any(o => string.Equals(o.OptionValue, value, StringComparison.OrdinalIgnoreCase)))
                        throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey,
                            $"Geçerli seçenekler: {string.Join(", ", options.Select(o => o.OptionValue))}");
                    break;
            }

            if (definition.ValidationRegex is { Length: > 0 } pattern
                && !Regex.IsMatch(value, pattern, RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey, "Değer tanımdaki kalıba uymuyor.");
            }
        }

        private static void ValidateRange(WmsSettingDefinition definition, decimal value)
        {
            if (definition.MinValue is { } min && value < min)
                throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey, $"Değer en az {min} olmalıdır.");
            if (definition.MaxValue is { } max && value > max)
                throw WmsErrors.WmsSettingValueInvalid(definition.SettingKey, $"Değer en fazla {max} olmalıdır.");
        }

        private static WmsSettingResponse MapToResponse(WmsSettingDefinition definition, string? companyValue, List<WmsSettingDefinitionOption> options) => new(
            definition.SettingKey,
            definition.CategoryCode,
            definition.DisplayName,
            definition.Description,
            definition.DataType,
            definition.InputType,
            definition.IsRequired,
            definition.DefaultValue,
            companyValue ?? definition.DefaultValue,
            companyValue is not null,
            definition.MinValue,
            definition.MaxValue,
            definition.ValidationRegex,
            definition.SortOrder,
            options.Where(o => o.SettingKey == definition.SettingKey)
                .Select(o => new WmsSettingOptionResponse(o.OptionValue, o.OptionLabel, o.SortOrder))
                .ToList());
    }
}
