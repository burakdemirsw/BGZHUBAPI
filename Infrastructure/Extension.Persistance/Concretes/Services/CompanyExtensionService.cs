using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Company;
using Extension.Application.DTOs.Company;
using Application.Repositories;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.ConnectionTest;
using Extension.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services
{
    public class CompanyExtensionService : ICompanyExtensionService
    {
        private readonly IExtensionCategoryRepository _extensionCategoryRepository;
        private readonly IExtensionTypeRepository _extensionTypeRepository;
        private readonly IExtensionDefinitionTypeRepository _extensionDefinitionTypeRepository;
        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly ICompanyExtensionSettingRepository _companyExtensionSettingRepository;
        private readonly IExtensionSettingDefinitionRepository _extensionSettingDefinitionRepository;
        private readonly IExtensionSettingCategoryRepository _extensionSettingCategoryRepository;
        private readonly ICompanyRepository _companyRepository;

        public CompanyExtensionService(
            IExtensionCategoryRepository extensionCategoryRepository,
            IExtensionTypeRepository extensionTypeRepository,
            IExtensionDefinitionTypeRepository extensionDefinitionTypeRepository,
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ICompanyExtensionRepository companyExtensionRepository,
            ICompanyExtensionSettingRepository companyExtensionSettingRepository,
            IExtensionSettingDefinitionRepository extensionSettingDefinitionRepository,
            IExtensionSettingCategoryRepository extensionSettingCategoryRepository,
            ICompanyRepository companyRepository)
        {
            _extensionCategoryRepository = extensionCategoryRepository;
            _extensionTypeRepository = extensionTypeRepository;
            _extensionDefinitionTypeRepository = extensionDefinitionTypeRepository;
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _companyExtensionRepository = companyExtensionRepository;
            _companyExtensionSettingRepository = companyExtensionSettingRepository;
            _extensionSettingDefinitionRepository = extensionSettingDefinitionRepository;
            _extensionSettingCategoryRepository = extensionSettingCategoryRepository;
            _companyRepository = companyRepository;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // KATEGORİLER
        // ══════════════════════════════════════════════════════════════════════════════

        public async Task<List<ExtensionCategoryResponse>> GetCategoriesAsync()
        {
            // Kategori başına extension sayısı tek sorguda gelsin diye tanımlar birlikte okunur.
            var items = await _extensionCategoryRepository
                .GetAll(tracking: false)
                .Select(x => new
                {
                    Category = x,
                    ExtensionCount = x.Extensions.Count
                })
                .OrderBy(x => x.Category.SortOrder)
                .ThenBy(x => x.Category.Name)
                .ToListAsync();

            return items.Select(x => MapToCategoryResponse(x.Category, x.ExtensionCount)).ToList();
        }

        public async Task<ExtensionCategoryResponse> CreateCategoryAsync(CreateExtensionCategoryRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
                throw new AppException("EXT_004", "Kategori kodu zorunludur.", 400);

            var normalizedCode = request.Code.Trim().ToLowerInvariant();
            var exists = await _extensionCategoryRepository
                .GetWhere(x => x.Code == normalizedCode, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.ExtensionCategoryCodeAlreadyExists;

            var entity = new ExtensionCategory
            {
                Id = Guid.NewGuid(),
                Code = normalizedCode,
                Name = request.Name,
                Description = request.Description,
                PhotoUrl = request.PhotoUrl,
                SortOrder = request.SortOrder,
                IsActive = request.IsActive,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _extensionCategoryRepository.AddAsync(entity);
            await _extensionCategoryRepository.SaveChangesAsync();

            return MapToCategoryResponse(entity, 0);
        }

        public async Task UpdateCategoryAsync(Guid id, UpdateExtensionCategoryRequest request)
        {
            var entity = await _extensionCategoryRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionCategoryNotFound;

            // Kod değiştirilmez: extension tanımları koda FK verir, değişim tüm bağları koparır.
            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.PhotoUrl = request.PhotoUrl;
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;

            _extensionCategoryRepository.Update(entity);
            await _extensionCategoryRepository.SaveChangesAsync();
        }

        public async Task DeleteCategoryAsync(Guid id)
        {
            var entity = await _extensionCategoryRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionCategoryNotFound;

            var isInUse = await _extensionDefinitionRepository
                .GetWhere(x => x.CategoryCode == entity.Code, tracking: false)
                .AnyAsync();

            if (isInUse)
                throw AppErrors.ExtensionCategoryHasExtensions;

            _extensionCategoryRepository.Remove(entity);
            await _extensionCategoryRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // BAĞLANTI TİPLERİ (API, Webhook, MCP ...)
        // ══════════════════════════════════════════════════════════════════════════════

        public async Task<List<ExtensionTypeResponse>> GetTypesAsync()
        {
            var items = await _extensionTypeRepository
                .GetAll(tracking: false)
                .Select(x => new
                {
                    Type = x,
                    ExtensionCount = x.ExtensionDefinitionTypes.Count
                })
                .OrderBy(x => x.Type.SortOrder)
                .ThenBy(x => x.Type.Name)
                .ToListAsync();

            return items.Select(x => MapToTypeResponse(x.Type, x.ExtensionCount)).ToList();
        }

        public async Task<ExtensionTypeResponse> CreateTypeAsync(CreateExtensionTypeRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
                throw AppErrors.ExtensionTypeInvalidRequest("Tip kodu zorunludur.");

            var name = RequireTypeName(request.Name);
            var normalizedCode = request.Code.Trim().ToLowerInvariant();
            var exists = await _extensionTypeRepository
                .GetWhere(x => x.Code == normalizedCode, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.ExtensionTypeCodeAlreadyExists;

            var entity = new ExtensionType
            {
                Id = Guid.NewGuid(),
                Code = normalizedCode,
                Name = name,
                Description = NormalizeText(request.Description),
                SortOrder = request.SortOrder,
                IsActive = request.IsActive,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _extensionTypeRepository.AddAsync(entity);
            await _extensionTypeRepository.SaveChangesAsync();

            return MapToTypeResponse(entity, 0);
        }

        public async Task UpdateTypeAsync(Guid id, UpdateExtensionTypeRequest request)
        {
            var entity = await _extensionTypeRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionTypeNotFound;

            // Kod değiştirilmez: eklentiler tipe kod ile bağlıdır.
            entity.Name = RequireTypeName(request.Name);
            entity.Description = NormalizeText(request.Description);
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;

            _extensionTypeRepository.Update(entity);
            await _extensionTypeRepository.SaveChangesAsync();
        }

        public async Task DeleteTypeAsync(Guid id)
        {
            var entity = await _extensionTypeRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionTypeNotFound;

            var isInUse = await _extensionDefinitionTypeRepository
                .GetWhere(x => x.TypeCode == entity.Code, tracking: false)
                .AnyAsync();

            if (isInUse)
                throw AppErrors.ExtensionTypeHasExtensions;

            _extensionTypeRepository.Remove(entity);
            await _extensionTypeRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // EXTENSION TANIMLARI
        // ══════════════════════════════════════════════════════════════════════════════

        public async Task<List<ExtensionDefinitionResponse>> GetDefinitionsAsync()
        {
            var items = await _extensionDefinitionRepository
                .GetAll(tracking: false)
                .Include(x => x.Category)
                .Include(x => x.Types)
                    .ThenInclude(t => t.Type)
                .OrderBy(x => x.Name)
                .ToListAsync();

            return items.Select(MapToDefinitionResponse).ToList();
        }

        public async Task<ExtensionDefinitionResponse> CreateDefinitionAsync(CreateExtensionDefinitionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
                throw new AppException("EXT_003", "Extension code zorunludur.", 400);

            var normalizedCode = request.Code.Trim().ToLowerInvariant();
            var exists = await _extensionDefinitionRepository
                .GetWhere(x => x.Code == normalizedCode, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.ExtensionDefinitionCodeAlreadyExists;

            var categoryCode = await EnsureCategoryExistsAsync(request.CategoryCode);
            var types = await ResolveTypesAsync(request.TypeCodes);

            var entity = new ExtensionDefinition
            {
                Id = Guid.NewGuid(),
                Code = normalizedCode,
                Name = request.Name,
                CategoryCode = categoryCode,
                PhotoUrl = request.PhotoUrl,
                Mention = NormalizeMention(request.Mention),
                IsActive = request.IsActive,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now,
                Types = types.Select(type => NewDefinitionType(type)).ToList()
            };

            await _extensionDefinitionRepository.AddAsync(entity);
            await _extensionDefinitionRepository.SaveChangesAsync();

            return MapToDefinitionResponse(entity);
        }

        public async Task UpdateDefinitionAsync(Guid id, UpdateExtensionDefinitionRequest request)
        {
            var entity = await _extensionDefinitionRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionDefinitionNotFound;

            entity.Name = request.Name;
            entity.CategoryCode = await EnsureCategoryExistsAsync(request.CategoryCode);
            entity.PhotoUrl = request.PhotoUrl;
            entity.Mention = NormalizeMention(request.Mention);
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.Now;

            _extensionDefinitionRepository.Update(entity);

            // Tipler gönderilmediyse (eski çağıranlar, satırdan aktif / pasif) kayıttaki tipler korunur.
            if (request.TypeCodes is not null)
                await ReplaceDefinitionTypesAsync(entity.Id, await ResolveTypesAsync(request.TypeCodes));

            await _extensionDefinitionRepository.SaveChangesAsync();
        }

        public async Task DeleteDefinitionAsync(Guid id)
        {
            var entity = await _extensionDefinitionRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionDefinitionNotFound;

            _extensionDefinitionRepository.Remove(entity);
            await _extensionDefinitionRepository.SaveChangesAsync();
        }

        public async Task<List<CompanyExtensionResponse>> GetCompanyExtensionsAsync(Guid companyId)
        {
            var items = await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Include(x => x.Extension)
                .OrderByDescending(x => x.Priority)
                .ThenBy(x => x.Extension.Name)
                .ToListAsync();

            return items.Select(MapToCompanyExtensionResponse).ToList();
        }

        public async Task<CompanyExtensionResponse> CreateCompanyExtensionAsync(CreateCompanyExtensionRequest request)
        {
            var companyExists = await _companyRepository
                .GetWhere(x => x.Id == request.CompanyId, tracking: false)
                .AnyAsync();

            if (!companyExists)
                throw AppErrors.CompanyNotFound;

            var extensionExists = await _extensionDefinitionRepository
                .GetWhere(x => x.Id == request.ExtensionId, tracking: false)
                .AnyAsync();

            if (!extensionExists)
                throw AppErrors.ExtensionDefinitionNotFound;

            var exists = await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == request.CompanyId && x.ExtensionId == request.ExtensionId, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.CompanyExtensionAlreadyExists;

            var entity = new CompanyExtension
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                ExtensionId = request.ExtensionId,
                IsEnabled = request.IsEnabled,
                IsChatEnabled = request.IsChatEnabled ?? true,
                Priority = request.Priority,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _companyExtensionRepository.AddAsync(entity);
            await _companyExtensionRepository.SaveChangesAsync();

            var created = await _companyExtensionRepository
                .GetWhere(x => x.Id == entity.Id, tracking: false)
                .Include(x => x.Extension)
                .FirstOrDefaultAsync();

            return MapToCompanyExtensionResponse(created ?? entity);
        }

        public async Task UpdateCompanyExtensionAsync(Guid id, UpdateCompanyExtensionRequest request)
        {
            var entity = await _companyExtensionRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanyExtensionNotFound;

            entity.IsEnabled = request.IsEnabled;
            if (request.IsChatEnabled.HasValue)
                entity.IsChatEnabled = request.IsChatEnabled.Value;
            entity.Priority = request.Priority;
            entity.UpdatedDate = DateTime.Now;

            _companyExtensionRepository.Update(entity);
            await _companyExtensionRepository.SaveChangesAsync();
        }

        public async Task DeleteCompanyExtensionAsync(Guid id)
        {
            var entity = await _companyExtensionRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanyExtensionNotFound;

            _companyExtensionRepository.Remove(entity);
            await _companyExtensionRepository.SaveChangesAsync();
        }

        public async Task<Guid> GetCompanyIdOfCompanyExtensionAsync(Guid id)
        {
            var companyIds = await _companyExtensionRepository
                .GetWhere(x => x.Id == id, tracking: false)
                .Select(x => x.CompanyId)
                .Take(1)
                .ToListAsync();

            return companyIds.Count > 0 ? companyIds[0] : throw AppErrors.CompanyExtensionNotFound;
        }

        public async Task<Guid> GetCompanyIdOfSettingAsync(Guid id)
        {
            var companyIds = await _companyExtensionSettingRepository
                .GetWhere(x => x.Id == id, tracking: false)
                .Select(x => x.CompanyId)
                .Take(1)
                .ToListAsync();

            return companyIds.Count > 0 ? companyIds[0] : throw AppErrors.CompanyExtensionSettingNotFound;
        }

        public async Task<List<CompanyExtensionSettingResponse>> GetSettingsAsync(Guid companyId, Guid extensionId)
        {
            var items = await _companyExtensionSettingRepository
                .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extensionId, tracking: false)
                .OrderBy(x => x.Key)
                .ToListAsync();

            // API anahtarı / şifre ekrana (ve tarayıcı önbelleğine) düz metin gitmesin
            var secretKeys = await _extensionSettingDefinitionRepository
                .GetWhere(x => x.ExtensionId == extensionId && x.InputType.ToLower() == "password", tracking: false)
                .Select(x => x.Key)
                .ToListAsync();

            return items
                .Select(MapToSettingResponse)
                .Select(s => secretKeys.Contains(s.Key) && !string.IsNullOrEmpty(s.Value)
                    ? s with { Value = CompanyExtensionSettingValues.Masked }
                    : s)
                .ToList();
        }

        public async Task<CompanyExtensionSettingResponse> CreateSettingAsync(CreateCompanyExtensionSettingRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Key))
                throw new AppException("EXT_004", "Setting key zorunludur.", 400);

            var key = request.Key.Trim();
            var exists = await _companyExtensionSettingRepository
                .GetWhere(
                    x => x.CompanyId == request.CompanyId &&
                         x.ExtensionId == request.ExtensionId &&
                         x.Key == key,
                    tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.CompanyExtensionSettingAlreadyExists;

            var entity = new CompanyExtensionSetting
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                ExtensionId = request.ExtensionId,
                Key = key,
                Value = request.Value,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _companyExtensionSettingRepository.AddAsync(entity);
            await ResetConnectionTestIfConnectionKeyAsync(entity.CompanyId, entity.ExtensionId, key);
            await _companyExtensionSettingRepository.SaveChangesAsync();

            return MapToSettingResponse(entity);
        }

        public async Task UpdateSettingAsync(Guid id, UpdateCompanyExtensionSettingRequest request)
        {
            var entity = await _companyExtensionSettingRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanyExtensionSettingNotFound;

            // Ekran maskeli değeri değiştirmeden geri gönderdi: kayıtlı anahtar korunur
            if (request.Value == CompanyExtensionSettingValues.Masked)
                return;

            // Ekran bütün alanları birlikte kaydeder: değeri değişmeyen alan testi sıfırlamaz
            if (entity.Value == request.Value)
                return;

            entity.Value = request.Value;
            entity.UpdatedDate = DateTime.Now;

            _companyExtensionSettingRepository.Update(entity);
            await ResetConnectionTestIfConnectionKeyAsync(entity.CompanyId, entity.ExtensionId, entity.Key);
            await _companyExtensionSettingRepository.SaveChangesAsync();
        }

        public async Task DeleteSettingAsync(Guid id)
        {
            var entity = await _companyExtensionSettingRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CompanyExtensionSettingNotFound;

            _companyExtensionSettingRepository.Remove(entity);
            await ResetConnectionTestIfConnectionKeyAsync(entity.CompanyId, entity.ExtensionId, entity.Key);
            await _companyExtensionSettingRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // AYAR KATEGORİLERİ
        // ══════════════════════════════════════════════════════════════════════════════

        public async Task<List<ExtensionSettingCategoryResponse>> GetSettingCategoriesAsync()
        {
            var items = await _extensionSettingCategoryRepository
                .GetAll(tracking: false)
                .Select(x => new { Category = x, DefinitionCount = x.SettingDefinitions.Count })
                .OrderBy(x => x.Category.SortOrder)
                .ThenBy(x => x.Category.Name)
                .ToListAsync();

            return items.Select(x => MapToSettingCategoryResponse(x.Category, x.DefinitionCount)).ToList();
        }

        public async Task<ExtensionSettingCategoryResponse> CreateSettingCategoryAsync(CreateExtensionSettingCategoryRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
                throw new AppException("EXT_008", "Ayar kategorisi kodu zorunludur.", 400);

            var normalizedCode = request.Code.Trim().ToLowerInvariant();
            var exists = await _extensionSettingCategoryRepository
                .GetWhere(x => x.Code == normalizedCode, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.ExtensionSettingCategoryCodeAlreadyExists;

            var entity = new ExtensionSettingCategory
            {
                Id = Guid.NewGuid(),
                Code = normalizedCode,
                Name = request.Name,
                Description = request.Description,
                SortOrder = request.SortOrder,
                IsActive = request.IsActive,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _extensionSettingCategoryRepository.AddAsync(entity);
            await _extensionSettingCategoryRepository.SaveChangesAsync();

            return MapToSettingCategoryResponse(entity, 0);
        }

        public async Task UpdateSettingCategoryAsync(Guid id, UpdateExtensionSettingCategoryRequest request)
        {
            var entity = await _extensionSettingCategoryRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionSettingCategoryNotFound;

            // Kod değiştirilmez: ayar tanımları koda FK verir.
            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;

            _extensionSettingCategoryRepository.Update(entity);
            await _extensionSettingCategoryRepository.SaveChangesAsync();
        }

        public async Task DeleteSettingCategoryAsync(Guid id)
        {
            var entity = await _extensionSettingCategoryRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionSettingCategoryNotFound;

            var isInUse = await _extensionSettingDefinitionRepository
                .GetWhere(x => x.CategoryCode == entity.Code, tracking: false)
                .AnyAsync();

            if (isInUse)
                throw AppErrors.ExtensionSettingCategoryHasDefinitions;

            _extensionSettingCategoryRepository.Remove(entity);
            await _extensionSettingCategoryRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // AYAR ALANI TANIMLARI
        // ══════════════════════════════════════════════════════════════════════════════

        public async Task<List<ExtensionSettingDefinitionResponse>> GetSettingDefinitionsAsync(Guid extensionId)
        {
            var items = await _extensionSettingDefinitionRepository
                .GetWhere(x => x.ExtensionId == extensionId, tracking: false)
                .Include(x => x.Category)
                .OrderBy(x => x.Category.SortOrder)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.DisplayName)
                .ToListAsync();

            return items.Select(x => MapToSettingDefinitionResponse(x, x.Category?.Name)).ToList();
        }

        public async Task<ExtensionSettingDefinitionResponse> CreateSettingDefinitionAsync(CreateExtensionSettingDefinitionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Key))
                throw new AppException("EXT_007", "Setting key zorunludur.", 400);

            var extensionExists = await _extensionDefinitionRepository
                .GetWhere(x => x.Id == request.ExtensionId, tracking: false)
                .AnyAsync();

            if (!extensionExists)
                throw AppErrors.ExtensionDefinitionNotFound;

            var normalizedKey = request.Key.Trim();
            var exists = await _extensionSettingDefinitionRepository
                .GetWhere(x => x.ExtensionId == request.ExtensionId && x.Key == normalizedKey, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.ExtensionSettingDefinitionKeyAlreadyExists;

            var category = await EnsureSettingCategoryExistsAsync(request.CategoryCode ?? ExtensionSettingCategoryCodes.Connection);

            var entity = new ExtensionSettingDefinition
            {
                Id = Guid.NewGuid(),
                ExtensionId = request.ExtensionId,
                Key = normalizedKey,
                CategoryCode = category.Code,
                DisplayName = request.DisplayName,
                InputType = request.InputType,
                IsRequired = request.IsRequired,
                Placeholder = request.Placeholder,
                DefaultValue = request.DefaultValue,
                SortOrder = request.SortOrder,
                IsActive = request.IsActive,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _extensionSettingDefinitionRepository.AddAsync(entity);
            await _extensionSettingDefinitionRepository.SaveChangesAsync();

            return MapToSettingDefinitionResponse(entity, category.Name);
        }

        public async Task UpdateSettingDefinitionAsync(Guid id, UpdateExtensionSettingDefinitionRequest request)
        {
            var entity = await _extensionSettingDefinitionRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionSettingDefinitionNotFound;

            if (request.CategoryCode is not null)
                entity.CategoryCode = (await EnsureSettingCategoryExistsAsync(request.CategoryCode)).Code;

            entity.Key = request.Key.Trim();
            entity.DisplayName = request.DisplayName;
            entity.InputType = request.InputType;
            entity.IsRequired = request.IsRequired;
            entity.Placeholder = request.Placeholder;
            entity.DefaultValue = request.DefaultValue;
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.Now;

            _extensionSettingDefinitionRepository.Update(entity);
            await _extensionSettingDefinitionRepository.SaveChangesAsync();
        }

        public async Task DeleteSettingDefinitionAsync(Guid id)
        {
            var entity = await _extensionSettingDefinitionRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionSettingDefinitionNotFound;

            _extensionSettingDefinitionRepository.Remove(entity);
            await _extensionSettingDefinitionRepository.SaveChangesAsync();
        }

        /// <summary>Tip kodlarını doğrular; kayıtlar tip sırasıyla, tekrarsız döner. Bilinmeyen kod ExtensionTypeNotFound.</summary>
        private async Task<List<ExtensionType>> ResolveTypesAsync(IReadOnlyList<string>? typeCodes)
        {
            var codes = (typeCodes ?? [])
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim().ToLowerInvariant())
                .Distinct()
                .ToList();

            if (codes.Count == 0)
                return [];

            var types = await _extensionTypeRepository
                .GetWhere(x => codes.Contains(x.Code), tracking: false)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .ToListAsync();

            if (types.Count != codes.Count)
                throw AppErrors.ExtensionTypeNotFound;

            return types;
        }

        /// <summary>Eklentinin tip bağlarını verilen tiplerle eşitler; kaydetmez (çağıran SaveChanges yapar).</summary>
        private async Task ReplaceDefinitionTypesAsync(Guid extensionId, List<ExtensionType> types)
        {
            var current = await _extensionDefinitionTypeRepository
                .GetWhere(x => x.ExtensionId == extensionId)
                .ToListAsync();

            var wanted = types.Select(type => type.Code).ToHashSet();
            _extensionDefinitionTypeRepository.RemoveRange(current.Where(link => !wanted.Contains(link.TypeCode)));

            var existing = current.Select(link => link.TypeCode).ToHashSet();
            foreach (var type in types.Where(type => !existing.Contains(type.Code)))
            {
                var link = NewDefinitionType(type);
                link.ExtensionId = extensionId;
                await _extensionDefinitionTypeRepository.AddAsync(link);
            }
        }

        private static ExtensionDefinitionType NewDefinitionType(ExtensionType type)
        {
            return new ExtensionDefinitionType
            {
                Id = Guid.NewGuid(),
                TypeCode = type.Code,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };
        }

        private static string RequireTypeName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw AppErrors.ExtensionTypeInvalidRequest("Tip adı zorunludur.");

            return name.Trim();
        }

        private static string? NormalizeText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        /// <summary>Kategori kodunu doğrular ve tabloda yazılı hâliyle döner (FK hedefi odur).</summary>
        private async Task<string> EnsureCategoryExistsAsync(string? categoryCode)
        {
            if (string.IsNullOrWhiteSpace(categoryCode))
                throw new AppException("EXT_005", "Kategori kodu zorunludur.", 400);

            var normalized = categoryCode.Trim().ToLowerInvariant();
            var category = await _extensionCategoryRepository
                .GetSingleAsync(x => x.Code == normalized, tracking: false);

            return category?.Code ?? throw AppErrors.ExtensionCategoryNotFound;
        }

        /// <summary>Ayar kategorisi kodunu doğrular; FK hedefi olan kayıt döner.</summary>
        private async Task<ExtensionSettingCategory> EnsureSettingCategoryExistsAsync(string categoryCode)
        {
            var normalized = categoryCode.Trim().ToLowerInvariant();
            return await _extensionSettingCategoryRepository.GetSingleAsync(x => x.Code == normalized, tracking: false)
                ?? throw AppErrors.ExtensionSettingCategoryNotFound;
        }

        private static ExtensionSettingCategoryResponse MapToSettingCategoryResponse(ExtensionSettingCategory entity, int definitionCount)
        {
            return new ExtensionSettingCategoryResponse(
                entity.Id,
                entity.Code,
                entity.Name,
                entity.Description,
                entity.SortOrder,
                entity.IsActive,
                definitionCount,
                entity.CreatedDate,
                entity.UpdatedDate);
        }

        private static ExtensionCategoryResponse MapToCategoryResponse(ExtensionCategory entity, int extensionCount)
        {
            return new ExtensionCategoryResponse(
                entity.Id,
                entity.Code,
                entity.Name,
                entity.Description,
                entity.PhotoUrl,
                entity.SortOrder,
                entity.IsActive,
                extensionCount,
                entity.CreatedDate,
                entity.UpdatedDate);
        }

        private static ExtensionTypeResponse MapToTypeResponse(ExtensionType entity, int extensionCount)
        {
            return new ExtensionTypeResponse(
                entity.Id,
                entity.Code,
                entity.Name,
                entity.Description,
                entity.SortOrder,
                entity.IsActive,
                extensionCount,
                entity.CreatedDate,
                entity.UpdatedDate);
        }

        private static ExtensionDefinitionResponse MapToDefinitionResponse(ExtensionDefinition entity)
        {
            // Tip yüklenmediyse (yeni kayıt) sıra kodda kalır; listede tip sırası geçerlidir.
            var typeCodes = entity.Types
                .OrderBy(link => link.Type?.SortOrder ?? int.MaxValue)
                .ThenBy(link => link.TypeCode)
                .Select(link => link.TypeCode)
                .ToList();

            return new ExtensionDefinitionResponse(
                entity.Id,
                entity.Code,
                entity.Name,
                entity.CategoryCode,
                entity.Category?.Name,
                entity.PhotoUrl,
                entity.Mention,
                entity.IsActive,
                entity.CreatedDate,
                entity.UpdatedDate,
                typeCodes,
                ExtensionConnectionTestCodes.IsTestable(entity.Code));
        }

        private static string? NormalizeMention(string? mention)
        {
            if (string.IsNullOrWhiteSpace(mention))
                return null;

            return mention.Trim();
        }

        private static CompanyExtensionResponse MapToCompanyExtensionResponse(CompanyExtension entity)
        {
            var code = entity.Extension?.Code ?? string.Empty;
            return new CompanyExtensionResponse(
                entity.Id,
                entity.CompanyId,
                entity.ExtensionId,
                code,
                entity.Extension?.Name ?? string.Empty,
                entity.IsEnabled,
                entity.Priority,
                entity.CreatedDate,
                entity.UpdatedDate,
                entity.IsChatEnabled,
                ExtensionConnectionTestCodes.IsTestable(code),
                entity.IsConnectionTestPassed,
                entity.ConnectionTestDate,
                entity.ConnectionTestMessage,
                entity.IsLegacyConnection,
                ExtensionConnectionReadiness.IsReady(code, entity.IsConnectionTestPassed, entity.IsLegacyConnection));
        }

        /// <summary>
        /// Bağlantı bilgisi (connection kategorisindeki alan) değişince eski test sonucu geçersizdir: eklenti yeniden test
        /// edilene kadar hazır sayılmaz. Otomasyon gibi diğer alanlar testi etkilemez. Kayıt, çağıranın SaveChanges'iyle
        /// birlikte yazılır (repository'ler aynı DbContext'i paylaşır).
        /// </summary>
        private async Task ResetConnectionTestIfConnectionKeyAsync(Guid companyId, Guid extensionId, string key)
        {
            var categoryCode = await _extensionSettingDefinitionRepository
                .GetWhere(x => x.ExtensionId == extensionId && x.Key == key, tracking: false)
                .Select(x => x.CategoryCode)
                .FirstOrDefaultAsync();

            // Tanımı olmayan anahtar da bağlantı bilgisi sayılır: sağlayıcı ayarları tanımdan bağımsız okur.
            if (categoryCode is not null &&
                !string.Equals(categoryCode, ExtensionSettingCategoryCodes.Connection, StringComparison.OrdinalIgnoreCase))
                return;

            var companyExtension = await _companyExtensionRepository
                .GetSingleAsync(x => x.CompanyId == companyId && x.ExtensionId == extensionId);
            if (companyExtension is null)
                return;

            companyExtension.IsConnectionTestPassed = null;
            companyExtension.ConnectionTestDate = null;
            companyExtension.ConnectionTestMessage = null;
            companyExtension.IsLegacyConnection = false;
            companyExtension.UpdatedDate = DateTime.Now;
        }

        private static CompanyExtensionSettingResponse MapToSettingResponse(CompanyExtensionSetting entity)
        {
            return new CompanyExtensionSettingResponse(
                entity.Id,
                entity.CompanyId,
                entity.ExtensionId,
                entity.Key,
                entity.Value,
                entity.CreatedDate,
                entity.UpdatedDate);
        }

        private static ExtensionSettingDefinitionResponse MapToSettingDefinitionResponse(ExtensionSettingDefinition entity, string? categoryName)
        {
            return new ExtensionSettingDefinitionResponse(
                entity.Id,
                entity.ExtensionId,
                entity.Key,
                entity.CategoryCode,
                categoryName,
                entity.DisplayName,
                entity.InputType,
                entity.IsRequired,
                entity.Placeholder,
                entity.DefaultValue,
                entity.SortOrder,
                entity.IsActive,
                entity.CreatedDate,
                entity.UpdatedDate);
        }
    }
}
