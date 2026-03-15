using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Address;

namespace Application.Services
{
    /// <summary>
    /// Country, City ve District adres işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface IAddressService
    {
        // Country
        Task<List<CountryResponse>> GetAllCountriesAsync();
        Task<CountryResponse> GetCountryByIdAsync(Guid id);
        Task<CountryResponse> CreateCountryAsync(CreateCountryRequest request);
        Task UpdateCountryAsync(Guid id, UpdateCountryRequest request);
        Task DeleteCountryAsync(Guid id);

        // City
        Task<List<CityResponse>> GetAllCitiesAsync();
        Task<CityResponse> GetCityByIdAsync(Guid id);
        Task<List<CityResponse>> GetCitiesByCountryIdAsync(Guid countryId);
        Task<CityResponse> CreateCityAsync(CreateCityRequest request);
        Task UpdateCityAsync(Guid id, UpdateCityRequest request);
        Task DeleteCityAsync(Guid id);

        // District
        Task<List<DistrictResponse>> GetAllDistrictsAsync();
        Task<DistrictResponse> GetDistrictByIdAsync(Guid id);
        Task<List<DistrictResponse>> GetDistrictsByCityIdAsync(Guid cityId);
        Task<DistrictResponse> CreateDistrictAsync(CreateDistrictRequest request);
        Task UpdateDistrictAsync(Guid id, UpdateDistrictRequest request);
        Task DeleteDistrictAsync(Guid id);
    }
}
