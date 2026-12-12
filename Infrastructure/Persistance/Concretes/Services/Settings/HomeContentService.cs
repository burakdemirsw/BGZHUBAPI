using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.SiteReference;
using Application.Repositories;
using Application.Services;
using Extension.Application.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public class HomeContentService : IHomeContentService
    {
        private const string CacheKey = "home-content";

        // Eklenti tanımı değişince önbellek ayrıca boşaltılmaz; ana sayfaya en geç bu sürede yansır.
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ISiteReferenceRepository _siteReferenceRepository;
        private readonly IMemoryCache _cache;

        public HomeContentService(
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ISiteReferenceRepository siteReferenceRepository,
            IMemoryCache cache)
        {
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _siteReferenceRepository = siteReferenceRepository;
            _cache = cache;
        }

        /// <inheritdoc />
        public async Task<HomeContentResponse> GetAsync(CancellationToken cancellationToken = default)
        {
            if (_cache.TryGetValue(CacheKey, out HomeContentResponse cached))
                return cached;

            var integrations = await _extensionDefinitionRepository
                .GetWhere(e => e.IsActive && e.Category.IsActive, tracking: false)
                .OrderBy(e => e.Category.SortOrder)
                .ThenBy(e => e.Category.Name)
                .ThenBy(e => e.Name)
                .Select(e => new HomeIntegrationResponse(e.Name, e.PhotoUrl))
                .ToListAsync(cancellationToken);
            var references = await _siteReferenceRepository
                .GetWhere(r => r.IsActive, tracking: false)
                .OrderBy(r => r.OrderIndex)
                .ThenBy(r => r.Name)
                .Select(r => new HomeReferenceResponse(r.Name, r.SiteUrl, r.LogoUrl, r.IsLogoLight))
                .ToListAsync(cancellationToken);

            var content = new HomeContentResponse(integrations, references);
            _cache.Set(CacheKey, content, CacheDuration);
            return content;
        }

        /// <inheritdoc />
        public void Invalidate() => _cache.Remove(CacheKey);
    }
}
