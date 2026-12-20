using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Company;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Extension.Persistance.Concretes.Services.Erp.Nebim;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Extension.Persistance.Concretes.Services
{
    /// <summary>
    /// AI araçlarının izinleri (dbo.ExtensionFunctionTools + dbo.CompanyExtensionToolPermissions). Yalnız genel
    /// (CompanyId = null) ve kodda karşılığı olan araçlar yönetilir; kodda olmayan kayıt sohbette zaten çalışmaz.
    /// </summary>
    public class ExtensionToolPermissionService : IExtensionToolPermissionService
    {
        // Görünen adı olmayan araçta açıklamanın ilk cümlesi kullanılır
        private static readonly char[] TitleEndCharacters = ['.', ';', ':'];
        private const int TitleMaxLength = 200;

        // Sohbet her mesajda izinleri okur; kısa süre önbellekte tutulur. İzin değişince bu sunucuda hemen, diğer
        // sunucularda süre dolunca (en geç bir dakikada) yansır.
        private static readonly TimeSpan AccessCacheDuration = TimeSpan.FromSeconds(60);
        private static int _accessCacheVersion;

        private readonly IExtensionFunctionToolRepository _toolRepository;
        private readonly ICompanyExtensionToolPermissionRepository _permissionRepository;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly IUserRepository _userRepository;
        private readonly IRoleUserService _roleUserService;
        private readonly IMarketplaceToolRouter _toolRouter;
        private readonly NebimToolCatalog _nebimToolCatalog;
        private readonly IMemoryCache _cache;

        public ExtensionToolPermissionService(
            IExtensionFunctionToolRepository toolRepository,
            ICompanyExtensionToolPermissionRepository permissionRepository,
            ICompanyExtensionRepository companyExtensionRepository,
            IUserRepository userRepository,
            IRoleUserService roleUserService,
            IMarketplaceToolRouter toolRouter,
            NebimToolCatalog nebimToolCatalog,
            IMemoryCache cache)
        {
            _toolRepository = toolRepository;
            _permissionRepository = permissionRepository;
            _companyExtensionRepository = companyExtensionRepository;
            _userRepository = userRepository;
            _roleUserService = roleUserService;
            _toolRouter = toolRouter;
            _nebimToolCatalog = nebimToolCatalog;
            _cache = cache;
        }

        public async Task<ExtensionToolPermissionsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var isSystemAdmin = await IsSystemAdminAsync(userId, cancellationToken);

            var tools = (await _toolRepository
                    .GetWhere(x => x.CompanyId == null && x.Extension.IsActive, tracking: false)
                    .Include(x => x.Extension)
                    .ThenInclude(x => x.Category)
                    .ToListAsync(cancellationToken))
                .Where(x => _toolRouter.CanHandle(x.ToolName) || _nebimToolCatalog.Contains(x.ToolName))
                .ToList();

            var connectedExtensionIds = (await _companyExtensionRepository
                    .GetWhere(x => x.CompanyId == companyId && x.IsEnabled, tracking: false)
                    .Select(x => x.ExtensionId)
                    .ToListAsync(cancellationToken))
                .ToHashSet();

            var companyChoices = await GetCompanyChoicesAsync(companyId, cancellationToken);

            var groups = tools
                .GroupBy(x => x.ExtensionId)
                .Select(group =>
                {
                    var extension = group.First().Extension;
                    return new ExtensionToolPermissionGroupResponse(
                        extension.Id,
                        extension.Name,
                        extension.Category?.Name,
                        connectedExtensionIds.Contains(extension.Id),
                        group
                            .OrderBy(x => x.SortOrder)
                            .ThenBy(x => x.ToolName)
                            .Select(x => MapToResponse(x, companyChoices, isSystemAdmin))
                            .ToList());
                })
                // Şirketin kullanmadığı eklentinin araçları yalnız Sistem Yöneticisi'ni ilgilendirir (genel ayar)
                .Where(group => isSystemAdmin || group.IsConnected)
                .OrderByDescending(group => group.IsConnected)
                .ThenBy(group => group.ExtensionName)
                .ToList();

            return new ExtensionToolPermissionsResponse(isSystemAdmin, groups);
        }

        public async Task<ExtensionToolPermissionResponse> SetCompanyPermissionAsync(Guid userId, SetExtensionToolPermissionRequest request, CancellationToken cancellationToken = default)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var isSystemAdmin = await IsSystemAdminAsync(userId, cancellationToken);
            var tool = await GetGlobalToolAsync(request.ToolId, tracking: false, cancellationToken);

            if (!tool.IsActive)
                throw AppErrors.ExtensionToolClosed;

            var permission = await _permissionRepository
                .GetWhere(x => x.CompanyId == companyId && x.ExtensionFunctionToolId == tool.Id)
                .FirstOrDefaultAsync(cancellationToken);

            var now = DateTime.Now;
            if (permission is null)
            {
                await _permissionRepository.AddAsync(new CompanyExtensionToolPermission
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    ExtensionFunctionToolId = tool.Id,
                    IsAllowed = request.IsAllowed,
                    CreatedDate = now,
                    UpdatedDate = now
                });
            }
            else
            {
                permission.IsAllowed = request.IsAllowed;
                permission.UpdatedDate = now;
                _permissionRepository.Update(permission);
            }

            await _permissionRepository.SaveChangesAsync();
            InvalidateAccessCache();

            return MapToResponse(tool, new Dictionary<Guid, bool> { [tool.Id] = request.IsAllowed }, isSystemAdmin);
        }

        public async Task<ExtensionToolPermissionResponse> SetGlobalAsync(Guid userId, SetExtensionToolGlobalRequest request, CancellationToken cancellationToken = default)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var tool = await GetGlobalToolAsync(request.ToolId, tracking: true, cancellationToken);

            tool.IsActive = request.IsActive;
            tool.IsAllowedByDefault = request.IsAllowedByDefault;
            tool.UpdatedDate = DateTime.Now;
            _toolRepository.Update(tool);
            await _toolRepository.SaveChangesAsync();
            InvalidateAccessCache();

            var companyChoices = await GetCompanyChoicesAsync(companyId, cancellationToken, tool.Id);
            return MapToResponse(tool, companyChoices, isSystemAdmin: true);
        }

        public async Task<ExtensionToolAccess> GetToolAccessAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default)
        {
            var cacheKey = $"exttool:access:{Volatile.Read(ref _accessCacheVersion)}:{companyId}:{extensionId}";
            if (_cache.TryGetValue(cacheKey, out ExtensionToolAccess? cached) && cached is not null)
                return cached;

            var access = await LoadToolAccessAsync(companyId, extensionId, cancellationToken);
            _cache.Set(cacheKey, access, AccessCacheDuration);
            return access;
        }

        private static void InvalidateAccessCache() => Interlocked.Increment(ref _accessCacheVersion);

        private async Task<ExtensionToolAccess> LoadToolAccessAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken)
        {
            var tools = await _toolRepository
                .GetWhere(x => x.CompanyId == null && x.ExtensionId == extensionId, tracking: false)
                .OrderBy(x => x.SortOrder)
                .ToListAsync(cancellationToken);

            var toolIds = tools.Select(x => x.Id).ToList();
            var companyChoices = await _permissionRepository
                .GetWhere(x => x.CompanyId == companyId && toolIds.Contains(x.ExtensionFunctionToolId), tracking: false)
                .ToDictionaryAsync(x => x.ExtensionFunctionToolId, x => x.IsAllowed, cancellationToken);

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var closed = new List<ExtensionClosedTool>();

            foreach (var tool in tools)
            {
                if (tool.IsActive && IsAllowedForCompany(tool, companyChoices))
                    allowed.Add(tool.ToolName);
                else
                    closed.Add(new ExtensionClosedTool(tool.ToolName, BuildTitle(tool), CanCompanyEnable: tool.IsActive));
            }

            return new ExtensionToolAccess(allowed, closed);
        }

        private static bool IsAllowedForCompany(ExtensionFunctionTool tool, IReadOnlyDictionary<Guid, bool> companyChoices) =>
            companyChoices.TryGetValue(tool.Id, out var isAllowed) ? isAllowed : tool.IsAllowedByDefault;

        private static ExtensionToolPermissionResponse MapToResponse(
            ExtensionFunctionTool tool,
            IReadOnlyDictionary<Guid, bool> companyChoices,
            bool isSystemAdmin) =>
            new(
                tool.Id,
                BuildTitle(tool),
                isSystemAdmin ? tool.ToolName : null,
                tool.ToolType,
                tool.IsActive,
                tool.IsAllowedByDefault,
                IsAllowedForCompany(tool, companyChoices));

        /// <summary>Görünen ad; yoksa açıklamanın ilk cümlesi (koddan yeni gelen araçta ad henüz yazılmamıştır).</summary>
        private static string BuildTitle(ExtensionFunctionTool tool)
        {
            if (!string.IsNullOrWhiteSpace(tool.DisplayName))
                return tool.DisplayName.Trim();

            var description = (tool.ToolDescription ?? string.Empty).Trim();
            var end = description.IndexOfAny(TitleEndCharacters);
            var title = (end > 0 ? description[..end] : description).Trim();
            if (title.Length == 0)
                return tool.ToolName;

            return title.Length > TitleMaxLength ? title[..TitleMaxLength] : title;
        }

        private async Task<Dictionary<Guid, bool>> GetCompanyChoicesAsync(Guid companyId, CancellationToken cancellationToken, Guid? toolId = null)
        {
            var query = _permissionRepository.GetWhere(x => x.CompanyId == companyId, tracking: false);
            if (toolId is { } id)
                query = query.Where(x => x.ExtensionFunctionToolId == id);

            return await query.ToDictionaryAsync(x => x.ExtensionFunctionToolId, x => x.IsAllowed, cancellationToken);
        }

        private async Task<ExtensionFunctionTool> GetGlobalToolAsync(Guid toolId, bool tracking, CancellationToken cancellationToken)
        {
            var tool = await _toolRepository
                .GetWhere(x => x.Id == toolId && x.CompanyId == null, tracking)
                .FirstOrDefaultAsync(cancellationToken);

            return tool ?? throw AppErrors.ExtensionFunctionToolNotFound;
        }

        private Task<bool> IsSystemAdminAsync(Guid userId, CancellationToken cancellationToken) =>
            _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

        private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await _userRepository
                .GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            return companyId is { } id && id != Guid.Empty ? id : throw AppErrors.CompanyAccessDenied;
        }
    }
}
