using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    /// <summary>
    /// Country, City ve District adres işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface IAddressService
    {
        // Country
        Task<List<Country>> GetAllCountriesAsync();
        Task<Country> GetCountryByIdAsync(Guid id);
        Task CreateCountryAsync(Country country);
        Task UpdateCountryAsync(Country country);
        Task DeleteCountryAsync(Guid id);

        // City
        Task<List<City>> GetAllCitiesAsync();
        Task<City> GetCityByIdAsync(Guid id);
        Task<List<City>> GetCitiesByCountryIdAsync(Guid countryId);
        Task CreateCityAsync(City city);
        Task UpdateCityAsync(City city);
        Task DeleteCityAsync(Guid id);

        // District
        Task<List<District>> GetAllDistrictsAsync();
        Task<District> GetDistrictByIdAsync(Guid id);
        Task<List<District>> GetDistrictsByCityIdAsync(Guid cityId);
        Task CreateDistrictAsync(District district);
        Task UpdateDistrictAsync(District district);
        Task DeleteDistrictAsync(Guid id);
    }
}
