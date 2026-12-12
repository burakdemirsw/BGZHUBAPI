using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Geography;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Geography;

/// <inheritdoc />
public class StorefrontGeographyService(IStorefrontGeographyRepository repository, IMemoryCache cache) : IStorefrontGeographyService
{
    /// <summary>Liste yalnız script'le değişir; ilçe ve mahalleler bellekte tutulur.</summary>
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(6);

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly StringComparer TurkishOrder = StringComparer.Create(Turkish, ignoreCase: true);

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontAddressOption>> GetOptionsAsync(string? city, string? district, CancellationToken cancellationToken = default)
    {
        var province = StorefrontProvinces.Find(city) ?? throw StorefrontErrors.CityUnknown;
        var districts = await GetDistrictsAsync(province.Code, cancellationToken);
        if (string.IsNullOrWhiteSpace(district))
            return districts.Select(d => new StorefrontAddressOption(d.Name, null)).ToList();

        var selected = Find(districts, d => d.Name, district) ?? throw StorefrontErrors.DistrictUnknown(province.Name);
        return await GetQuartersAsync(selected.Code, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontAddressLocation> ResolveAsync(string city, string district, string? quarter, CancellationToken cancellationToken = default)
    {
        var province = StorefrontProvinces.Find(city) ?? throw StorefrontErrors.CityUnknown;
        var districts = await GetDistrictsAsync(province.Code, cancellationToken);

        // Mahalle listesi yüklenmemiş kurulumda adres girildiği gibi kabul edilir, sipariş durmaz.
        if (districts.Count == 0)
            return new StorefrontAddressLocation(province.Name, district, quarter, null);

        var selected = Find(districts, d => d.Name, district) ?? throw StorefrontErrors.DistrictUnknown(province.Name);
        if (quarter is null)
            return new StorefrontAddressLocation(province.Name, selected.Name, null, null);

        var quarters = await GetQuartersAsync(selected.Code, cancellationToken);
        var option = Find(quarters, q => q.Name, quarter) ?? throw StorefrontErrors.QuarterUnknown(selected.Name);
        return new StorefrontAddressLocation(province.Name, selected.Name, option.Name, option.PostalCode);
    }

    private Task<IReadOnlyList<StorefrontDistrictModel>> GetDistrictsAsync(string cityCode, CancellationToken cancellationToken)
        => GetCachedAsync<StorefrontDistrictModel>($"storefront:districts:{cityCode}", async () =>
            (await repository.GetDistrictsAsync(cityCode, cancellationToken))
                .Select(d => d with { Name = ToTitle(d.Name) })
                .OrderBy(d => d.Name, TurkishOrder)
                .ToList());

    private Task<IReadOnlyList<StorefrontAddressOption>> GetQuartersAsync(string districtCode, CancellationToken cancellationToken)
        => GetCachedAsync<StorefrontAddressOption>($"storefront:quarters:{districtCode}", async () =>
            (await repository.GetQuartersAsync(districtCode, cancellationToken))
                .Select(q => new StorefrontAddressOption(QuarterLabel(q), q.PostalCode))
                .OrderBy(q => q.Name, TurkishOrder)
                .ToList());

    /// <summary>Boş liste önbelleğe alınmaz: liste sonradan yüklenirse hemen görünsün.</summary>
    private async Task<IReadOnlyList<T>> GetCachedAsync<T>(string key, Func<Task<List<T>>> load)
    {
        if (cache.TryGetValue(key, out IReadOnlyList<T>? cached) && cached is not null)
            return cached;

        var items = await load();
        if (items.Count > 0)
            cache.Set<IReadOnlyList<T>>(key, items, CacheDuration);
        return items;
    }

    /// <summary>
    /// Mahallenin adreste yazılan adı; ilçe içinde tekildir: "Caferağa Mah.", "Cumhuriyet Mah. (Sarıkavak)" (beldedeki
    /// mahalle), "Akdurak Köyü".
    /// </summary>
    private static string QuarterLabel(StorefrontQuarterModel quarter)
        => quarter.IsVillage ? $"{quarter.Name} Köyü"
            : quarter.TownName is null ? $"{quarter.Name} Mah."
            : $"{quarter.Name} Mah. ({quarter.TownName})";

    /// <summary>Kayıttaki büyük harfli ilçe adı: "KADIKÖY" → "Kadıköy".</summary>
    private static string ToTitle(string name) => Turkish.TextInfo.ToTitleCase(name.Trim().ToLower(Turkish));

    private static T? Find<T>(IEnumerable<T> items, Func<T, string> name, string value) where T : class
    {
        var key = StorefrontSearchText.Normalize(value);
        return items.FirstOrDefault(i => StorefrontSearchText.Normalize(name(i)) == key);
    }
}
