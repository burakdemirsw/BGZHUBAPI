using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Geography;
using Storefront.Application.Repositories;
using Storefront.Persistance.Context;

namespace Storefront.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class StorefrontGeographyRepository(StorefrontDbContext context) : IStorefrontGeographyRepository
{
    /// <inheritdoc />
    public Task<List<StorefrontDistrictModel>> GetDistrictsAsync(string cityCode, CancellationToken cancellationToken = default)
        => context.Districts.AsNoTracking()
            .Where(d => d.CityCode == cityCode && d.IsActive
                        && context.Quarters.Any(q => q.DistrictCode == d.DistrictCode && q.IsActive))
            .Select(d => new StorefrontDistrictModel(d.DistrictCode, d.DistrictName))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<List<StorefrontQuarterModel>> GetQuartersAsync(string districtCode, CancellationToken cancellationToken = default)
        => context.Quarters.AsNoTracking()
            .Where(q => q.DistrictCode == districtCode && q.IsActive)
            .Select(q => new StorefrontQuarterModel(q.QuarterName, q.TownName, q.PostalCode, q.IsVillage))
            .ToListAsync(cancellationToken);
}
