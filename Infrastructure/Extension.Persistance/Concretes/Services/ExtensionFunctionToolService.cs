using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Extension.Application.DTOs.Company;
using Application.Repositories;
using Extension.Application.Repositories;
using Ai.Application.Services;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Extension.Persistance.Concretes.Services.Erp.Nebim;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

using Extension.Application;

namespace Extension.Persistance.Concretes.Services
{
    /// <summary>
    /// Extension function tool tanımlarının CRUD yönetimi.
    /// Tool adı OpenAI function name kurallarına uymak zorundadır; parametre ve şema alanları geçerli JSON olmalıdır.
    /// </summary>
    public class ExtensionFunctionToolService : IExtensionFunctionToolService
    {
        // OpenAI function name kısıtı: harf, rakam, alt çizgi ve tire; en fazla 64 karakter.
        private static readonly Regex ToolNamePattern = new("^[A-Za-z0-9_-]{1,64}$", RegexOptions.Compiled);

        // OpenAI'ye gönderilen tool JSON'u ile aynı biçim (snake_case, null alanlar atlanır).
        private static readonly JsonSerializerOptions ParametersJsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly IExtensionFunctionToolRepository _extensionFunctionToolRepository;
        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IMarketplaceToolRouter _marketplaceToolRouter;
        private readonly NebimToolCatalog _nebimToolCatalog;

        public ExtensionFunctionToolService(
            IExtensionFunctionToolRepository extensionFunctionToolRepository,
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ICompanyRepository companyRepository,
            IMarketplaceToolRouter marketplaceToolRouter,
            NebimToolCatalog nebimToolCatalog)
        {
            _extensionFunctionToolRepository = extensionFunctionToolRepository;
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _companyRepository = companyRepository;
            _marketplaceToolRouter = marketplaceToolRouter;
            _nebimToolCatalog = nebimToolCatalog;
        }

        public async Task<PagedResult<ExtensionFunctionToolResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _extensionFunctionToolRepository
                .GetAll(tracking: false)
                .Include(x => x.Extension)
                .AsQueryable();

            if (request.CompanyId != Guid.Empty)
                query = query.Where(x => x.CompanyId == null || x.CompanyId == request.CompanyId);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var search = request.SearchTerm.Trim().ToLower();
                query = query.Where(x =>
                    x.ToolName.ToLower().Contains(search) ||
                    x.ToolDescription.ToLower().Contains(search) ||
                    x.Extension.Code.ToLower().Contains(search) ||
                    x.Extension.Name.ToLower().Contains(search));
            }

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(x => x.Extension.Name)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.ToolName)
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<ExtensionFunctionToolResponse>.Create(
                items.Select(MapToResponse).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<List<ExtensionFunctionToolResponse>> GetAllAsync()
        {
            var items = await _extensionFunctionToolRepository
                .GetAll(tracking: false)
                .Include(x => x.Extension)
                .OrderBy(x => x.Extension.Name)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.ToolName)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<List<ExtensionFunctionToolResponse>> GetByExtensionIdAsync(Guid extensionId)
        {
            var items = await _extensionFunctionToolRepository
                .GetWhere(x => x.ExtensionId == extensionId, tracking: false)
                .Include(x => x.Extension)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.ToolName)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<List<ExtensionFunctionToolResponse>> GetByCompanyIdAsync(Guid companyId)
        {
            var items = await _extensionFunctionToolRepository
                .GetWhere(x => x.CompanyId == null || x.CompanyId == companyId, tracking: false)
                .Include(x => x.Extension)
                .OrderBy(x => x.Extension.Name)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.ToolName)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<ExtensionFunctionToolResponse> GetByIdAsync(Guid id)
        {
            var entity = await _extensionFunctionToolRepository
                .GetWhere(x => x.Id == id, tracking: false)
                .Include(x => x.Extension)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.ExtensionFunctionToolNotFound;

            return MapToResponse(entity);
        }

        public async Task<ExtensionFunctionToolResponse> CreateAsync(CreateExtensionFunctionToolRequest request)
        {
            var toolName = NormalizeToolName(request.ToolName);
            ValidateJson(request.ParametersJson);
            ValidateJson(request.SchemaJson);

            var extension = await EnsureExtensionExistsAsync(request.ExtensionId);
            await EnsureCompanyExistsAsync(request.CompanyId);
            await EnsureToolNameIsUniqueAsync(request.ExtensionId, request.CompanyId, toolName, excludeId: null);

            var entity = new ExtensionFunctionTool
            {
                Id = Guid.NewGuid(),
                ExtensionId = request.ExtensionId,
                CompanyId = request.CompanyId,
                ToolName = toolName,
                ToolDescription = request.ToolDescription.Trim(),
                ParametersJson = NormalizeOptionalText(request.ParametersJson),
                SchemaJson = NormalizeOptionalText(request.SchemaJson),
                ExamplePrompt = NormalizeOptionalText(request.ExamplePrompt),
                IsActive = request.IsActive,
                TimeoutSeconds = request.TimeoutSeconds > 0 ? request.TimeoutSeconds : 30,
                SortOrder = request.SortOrder,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _extensionFunctionToolRepository.AddAsync(entity);
            await _extensionFunctionToolRepository.SaveChangesAsync();

            entity.Extension = extension;
            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateExtensionFunctionToolRequest request)
        {
            var entity = await _extensionFunctionToolRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionFunctionToolNotFound;

            var toolName = NormalizeToolName(request.ToolName);
            ValidateJson(request.ParametersJson);
            ValidateJson(request.SchemaJson);

            await EnsureExtensionExistsAsync(request.ExtensionId);
            await EnsureCompanyExistsAsync(request.CompanyId);
            await EnsureToolNameIsUniqueAsync(request.ExtensionId, request.CompanyId, toolName, excludeId: id);

            entity.ExtensionId = request.ExtensionId;
            entity.CompanyId = request.CompanyId;
            entity.ToolName = toolName;
            entity.ToolDescription = request.ToolDescription.Trim();
            entity.ParametersJson = NormalizeOptionalText(request.ParametersJson);
            entity.SchemaJson = NormalizeOptionalText(request.SchemaJson);
            entity.ExamplePrompt = NormalizeOptionalText(request.ExamplePrompt);
            entity.IsActive = request.IsActive;
            entity.TimeoutSeconds = request.TimeoutSeconds > 0 ? request.TimeoutSeconds : 30;
            entity.SortOrder = request.SortOrder;
            entity.UpdatedDate = DateTime.Now;

            _extensionFunctionToolRepository.Update(entity);
            await _extensionFunctionToolRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _extensionFunctionToolRepository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ExtensionFunctionToolNotFound;

            _extensionFunctionToolRepository.Remove(entity);
            await _extensionFunctionToolRepository.SaveChangesAsync();
        }

        public async Task<ExtensionFunctionToolSyncResponse> SyncFromCodeAsync(Guid? extensionId = null)
        {
            var hasExtensionFilter = extensionId.HasValue && extensionId.Value != Guid.Empty;

            var extensionsQuery = _extensionDefinitionRepository.GetAll(tracking: false);
            if (hasExtensionFilter)
                extensionsQuery = extensionsQuery.Where(x => x.Id == extensionId!.Value);

            var extensions = await extensionsQuery.OrderBy(x => x.Name).ToListAsync();
            if (hasExtensionFilter && extensions.Count == 0)
                throw AppErrors.ExtensionDefinitionNotFound;

            var extensionIds = extensions.Select(x => x.Id).ToList();

            // Yalnızca global (CompanyId = null) kayıtlar koddan beslenir; şirkete özel kayıtlara dokunulmaz.
            var existingTools = await _extensionFunctionToolRepository
                .GetWhere(x => x.CompanyId == null && extensionIds.Contains(x.ExtensionId))
                .ToListAsync();

            var inserted = 0;
            var updated = 0;
            var unchanged = 0;
            var extensionsWithoutTools = new List<string>();
            var touched = new List<ExtensionFunctionTool>();
            var now = DateTime.Now;

            foreach (var extension in extensions)
            {
                var codeTools = ResolveCodeTools(extension);
                if (codeTools.Count == 0)
                {
                    extensionsWithoutTools.Add(extension.Code);
                    continue;
                }

                var existingForExtension = existingTools
                    .Where(x => x.ExtensionId == extension.Id)
                    .ToList();

                for (var index = 0; index < codeTools.Count; index++)
                {
                    var tool = codeTools[index];
                    if (string.IsNullOrWhiteSpace(tool.Name))
                        continue;

                    var toolName = tool.Name.Trim();
                    var description = NormalizeOptionalText(tool.Description) ?? toolName;
                    var parametersJson = tool.Parameters is null
                        ? null
                        : JsonSerializer.Serialize(tool.Parameters, ParametersJsonOptions);

                    var toolType = ExtensionToolTypes.FromDescription(tool.Description);

                    var existing = existingForExtension.FirstOrDefault(x =>
                        string.Equals(x.ToolName, toolName, StringComparison.OrdinalIgnoreCase));

                    if (existing is null)
                    {
                        var entity = new ExtensionFunctionTool
                        {
                            Id = Guid.NewGuid(),
                            ExtensionId = extension.Id,
                            CompanyId = null,
                            ToolName = toolName,
                            ToolDescription = description,
                            ParametersJson = parametersJson,
                            ToolType = toolType,
                            // Yeni okuma aracı açık, yeni yazma aracı kapalı başlar: Sistem Yöneticisi denedikten sonra
                            // Araç İzinleri'nden açar, ardından her şirket kendi iznini verir.
                            IsActive = toolType == ExtensionToolTypes.Read,
                            IsAllowedByDefault = toolType == ExtensionToolTypes.Read,
                            TimeoutSeconds = 30,
                            SortOrder = index,
                            CreatedDate = now,
                            UpdatedDate = now
                        };

                        await _extensionFunctionToolRepository.AddAsync(entity);
                        existingForExtension.Add(entity);
                        entity.Extension = extension;
                        touched.Add(entity);
                        inserted++;
                        continue;
                    }

                    var hasChanges =
                        !string.Equals(existing.ToolDescription, description, StringComparison.Ordinal) ||
                        !string.Equals(existing.ParametersJson, parametersJson, StringComparison.Ordinal) ||
                        !string.Equals(existing.ToolType, toolType, StringComparison.Ordinal) ||
                        existing.SortOrder != index;

                    // IsActive, IsAllowedByDefault, DisplayName, TimeoutSeconds, SchemaJson ve ExamplePrompt admin
                    // tarafından yönetilir; koddan ezilmez. Tip koddan gelir.
                    if (hasChanges)
                    {
                        existing.ToolDescription = description;
                        existing.ParametersJson = parametersJson;
                        existing.ToolType = toolType;
                        existing.SortOrder = index;
                        existing.UpdatedDate = now;
                        _extensionFunctionToolRepository.Update(existing);
                        updated++;
                    }
                    else
                    {
                        unchanged++;
                    }

                    existing.Extension = extension;
                    touched.Add(existing);
                }
            }

            if (inserted > 0 || updated > 0)
                await _extensionFunctionToolRepository.SaveChangesAsync();

            return new ExtensionFunctionToolSyncResponse(
                inserted,
                updated,
                unchanged,
                extensionsWithoutTools,
                touched.Select(MapToResponse).ToList());
        }

        /// <summary>
        /// Extension kodu üzerinden tool bulunamazsa mention takma adlarıyla tekrar dener (AiChatService ile aynı çözümleme).
        /// </summary>
        private IReadOnlyList<OpenAiTool> ResolveCodeTools(ExtensionDefinition extension)
        {
            var candidates = new[] { extension.Code }
                .Concat(ExtensionMentionAliases.Parse(extension.Mention));

            foreach (var candidate in candidates)
            {
                var tools = _marketplaceToolRouter.GetTools(candidate);
                if (tools.Count > 0)
                    return tools;
            }

            return _nebimToolCatalog.GetTools(extension.Code);
        }

        private async Task<ExtensionDefinition> EnsureExtensionExistsAsync(Guid extensionId)
        {
            var extension = await _extensionDefinitionRepository
                .GetWhere(x => x.Id == extensionId, tracking: false)
                .FirstOrDefaultAsync();

            if (extension is null)
                throw AppErrors.ExtensionDefinitionNotFound;

            return extension;
        }

        private async Task EnsureCompanyExistsAsync(Guid? companyId)
        {
            if (!companyId.HasValue || companyId.Value == Guid.Empty)
                return;

            var exists = await _companyRepository
                .GetWhere(x => x.Id == companyId.Value, tracking: false)
                .AnyAsync();

            if (!exists)
                throw AppErrors.CompanyNotFound;
        }

        private async Task EnsureToolNameIsUniqueAsync(Guid extensionId, Guid? companyId, string toolName, Guid? excludeId)
        {
            var normalized = toolName.ToLower();
            var exists = await _extensionFunctionToolRepository
                .GetWhere(x =>
                    x.ExtensionId == extensionId &&
                    x.CompanyId == companyId &&
                    x.ToolName.ToLower() == normalized &&
                    (excludeId == null || x.Id != excludeId.Value), tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.ExtensionFunctionToolNameAlreadyExists;
        }

        private static string NormalizeToolName(string? toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName))
                throw AppErrors.ExtensionFunctionToolNameRequired;

            var normalized = toolName.Trim();
            if (!ToolNamePattern.IsMatch(normalized))
                throw AppErrors.ExtensionFunctionToolNameInvalid;

            return normalized;
        }

        private static void ValidateJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return;

            try
            {
                using var document = JsonDocument.Parse(json);
            }
            catch (JsonException)
            {
                throw AppErrors.ExtensionFunctionToolInvalidJson;
            }
        }

        private static string? NormalizeOptionalText(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim();
        }

        private static ExtensionFunctionToolResponse MapToResponse(ExtensionFunctionTool entity)
        {
            return new ExtensionFunctionToolResponse(
                entity.Id,
                entity.ExtensionId,
                entity.Extension?.Code ?? string.Empty,
                entity.Extension?.Name ?? string.Empty,
                entity.CompanyId,
                entity.ToolName,
                entity.ToolDescription,
                entity.ParametersJson,
                entity.SchemaJson,
                entity.ExamplePrompt,
                entity.IsActive,
                entity.TimeoutSeconds,
                entity.SortOrder,
                entity.CreatedDate,
                entity.UpdatedDate,
                entity.ToolType,
                entity.IsAllowedByDefault,
                entity.DisplayName);
        }
    }
}
