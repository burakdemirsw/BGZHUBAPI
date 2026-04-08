using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Application.Helpers;
using Application.Repositories;
using Application.Services;
using Domain.Entities;

namespace Persistance.Concretes.Services.Common;

/// <summary>
/// Şehir/ilçe verilerini IMemoryCache ile cache'leyerek fuzzy matching yapar.
/// 81 il + ~1000 ilçe → in-memory için ideal boyut.
/// Singleton olarak register edilir; Scoped repository'lere IServiceScopeFactory ile erişir.
/// </summary>
public class LocationCacheService : ILocationCacheService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<LocationCacheService> _logger;

    private static readonly Guid CountryTurkiye = Guid.Parse("D7703954-E0CC-43DF-8C1F-6C22278F6708");
    private const string CitiesCacheKey = "location:cities:tr";
    private static string DistrictsCacheKey(Guid cityId) => $"location:districts:{cityId}";
    private static string NeighbourhoodsCacheKey(Guid cityId) => $"location:neighbourhoods:{cityId}";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(6);

    public LocationCacheService(
        IServiceScopeFactory scopeFactory,
        IMemoryCache cache,
        ILogger<LocationCacheService> logger)
    {
        _scopeFactory = scopeFactory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IReadOnlyList<City>> GetCitiesAsync()
    {
        return await _cache.GetOrCreateAsync(CitiesCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<ICityRepository>();

            var cities = await repo
                .GetWhere(c => !c.IsBlocked && c.CountryId == CountryTurkiye, tracking: false)
                .ToListAsync();

            _logger.LogInformation("Şehir cache yüklendi: {Count} kayıt", cities.Count);
            return (IReadOnlyList<City>)cities.AsReadOnly();
        }) ?? [];
    }

    public async Task<IReadOnlyList<District>> GetDistrictsByCityIdAsync(Guid cityId)
    {
        return await _cache.GetOrCreateAsync(DistrictsCacheKey(cityId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDistrictRepository>();

            var districts = await repo
                .GetWhere(d => !d.IsBlocked && d.CityId == cityId, tracking: false)
                .ToListAsync();

            _logger.LogInformation("İlçe cache yüklendi: CityId={CityId}, {Count} kayıt", cityId, districts.Count);
            return (IReadOnlyList<District>)districts.AsReadOnly();
        }) ?? [];
    }

    public async Task<City?> FindCityAsync(string input)
    {
        var cities = await GetCitiesAsync();
        var candidates = cities.Select(c => (c, c.Name)).ToList();
        return TurkishTextHelper.FindBestMatch(input, candidates, maxDistance: 3);
    }

    public async Task<District?> FindDistrictAsync(Guid cityId, string input)
    {
        var districts = await GetDistrictsByCityIdAsync(cityId);
        var candidates = districts.Select(d => (d, d.Name)).ToList();
        return TurkishTextHelper.FindBestMatch(input, candidates, maxDistance: 3);
    }

    public async Task<IReadOnlyList<Neighbourhood>> GetNeighbourhoodsByCityIdAsync(Guid cityId)
    {
        return await _cache.GetOrCreateAsync(NeighbourhoodsCacheKey(cityId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<INeighbourhoodRepository>();

            var neighbourhoods = await repo
                .GetWhere(n => n.IsActive && n.District.CityId == cityId, tracking: false)
                .Include(n => n.District)
                .ToListAsync();

            _logger.LogInformation("Mahalle cache yüklendi: CityId={CityId}, {Count} kayıt", cityId, neighbourhoods.Count);
            return (IReadOnlyList<Neighbourhood>)neighbourhoods.AsReadOnly();
        }) ?? [];
    }

    public async Task<District?> FindDistrictByNeighbourhoodAsync(Guid cityId, string neighbourhoodInput)
    {
        var neighbourhoods = await GetNeighbourhoodsByCityIdAsync(cityId);
        var candidates = neighbourhoods.Select(n => (n, n.Name)).ToList();
        var matched = TurkishTextHelper.FindBestMatch(neighbourhoodInput, candidates, maxDistance: 3);
        return matched?.District;
    }

    /// <inheritdoc/>
    public async Task<(City City, District District)?> FindCityByDistrictAsync(string districtInput)
    {
        var cities = await GetCitiesAsync();

        District? bestDistrict = null;
        City? bestCity = null;
        var bestDistance = int.MaxValue;
        var normalizedInput = TurkishTextHelper.Normalize(districtInput);

        if (string.IsNullOrEmpty(normalizedInput))
            return null;

        foreach (var city in cities)
        {
            var districts = await GetDistrictsByCityIdAsync(city.Id);

            foreach (var district in districts)
            {
                var normalizedName = TurkishTextHelper.Normalize(district.Name);

                // Exact match → hemen dön
                if (normalizedName == normalizedInput)
                    return (city, district);

                var distance = TurkishTextHelper.LevenshteinDistance(normalizedInput, normalizedName);
                var threshold = Math.Min(3, Math.Max(1, normalizedName.Length / 3));

                if (distance < bestDistance && distance <= threshold)
                {
                    bestDistance = distance;
                    bestDistrict = district;
                    bestCity = city;
                }
            }
        }

        if (bestCity is not null && bestDistrict is not null)
        {
            _logger.LogInformation(
                "İlçe adından şehir bulundu: Girdi='{Input}' → İlçe='{District}', Şehir='{City}'",
                districtInput, bestDistrict.Name, bestCity.Name);
            return (bestCity, bestDistrict);
        }

        return null;
    }
}
