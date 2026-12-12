using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Geography;

namespace Storefront.Application.Repositories;

/// <summary>Ortak ilçe / mahalle tablolarından (WmsDistrict, WmsQuarter) salt okunur listeler.</summary>
public interface IStorefrontGeographyRepository
{
    /// <summary>
    /// İlin ilçeleri. Yalnız mahallesi tanımlı ilçeler döner: WmsDistrict'te sipariş aktarımından kalma, ilçe olmayan
    /// kayıtlar ("Ev", "Ofis") da vardır.
    /// </summary>
    Task<List<StorefrontDistrictModel>> GetDistrictsAsync(string cityCode, CancellationToken cancellationToken = default);

    /// <summary>İlçenin mahalle ve köyleri.</summary>
    Task<List<StorefrontQuarterModel>> GetQuartersAsync(string districtCode, CancellationToken cancellationToken = default);
}
