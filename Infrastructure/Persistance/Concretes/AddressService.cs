using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes
{
    public class AddressService : IAddressService
    {
        private readonly ICountryRepository _countryRepository;
        private readonly ICityRepository _cityRepository;
        private readonly IDistrictRepository _districtRepository;

        public AddressService(
            ICountryRepository countryRepository,
            ICityRepository cityRepository,
            IDistrictRepository districtRepository)
        {
            _countryRepository = countryRepository;
            _cityRepository = cityRepository;
            _districtRepository = districtRepository;
        }

        // ── Country ──

        public async Task<List<Country>> GetAllCountriesAsync()
        {
            return await _countryRepository.GetAll(tracking: false).ToListAsync();
        }

        public async Task<Country> GetCountryByIdAsync(Guid id)
        {
            return await _countryRepository.GetByIdAsync(id);
        }

        public async Task CreateCountryAsync(Country country)
        {
            country.Id = Guid.NewGuid();
            country.CreatedDate = DateTime.UtcNow;
            country.UpdatedDate = DateTime.UtcNow;

            await _countryRepository.AddAsync(country);
            await _countryRepository.SaveChangesAsync();
        }

        public async Task UpdateCountryAsync(Country country)
        {
            country.UpdatedDate = DateTime.UtcNow;

            _countryRepository.Update(country);
            await _countryRepository.SaveChangesAsync();
        }

        public async Task DeleteCountryAsync(Guid id)
        {
            var country = await _countryRepository.GetByIdAsync(id);
            if (country == null)
                throw AppErrors.CountryNotFound;

            _countryRepository.Remove(country);
            await _countryRepository.SaveChangesAsync();
        }

        // ── City ──

        public async Task<List<City>> GetAllCitiesAsync()
        {
            return await _cityRepository.GetAll(tracking: false).ToListAsync();
        }

        public async Task<City> GetCityByIdAsync(Guid id)
        {
            return await _cityRepository.GetByIdAsync(id);
        }

        public async Task<List<City>> GetCitiesByCountryIdAsync(Guid countryId)
        {
            return await _cityRepository
                .GetWhere(c => c.CountryId == countryId, tracking: false)
                .ToListAsync();
        }

        public async Task CreateCityAsync(City city)
        {
            city.Id = Guid.NewGuid();
            city.CreatedDate = DateTime.UtcNow;
            city.UpdatedDate = DateTime.UtcNow;

            await _cityRepository.AddAsync(city);
            await _cityRepository.SaveChangesAsync();
        }

        public async Task UpdateCityAsync(City city)
        {
            city.UpdatedDate = DateTime.UtcNow;

            _cityRepository.Update(city);
            await _cityRepository.SaveChangesAsync();
        }

        public async Task DeleteCityAsync(Guid id)
        {
            var city = await _cityRepository.GetByIdAsync(id);
            if (city == null)
                throw AppErrors.CityNotFound;

            _cityRepository.Remove(city);
            await _cityRepository.SaveChangesAsync();
        }

        // ── District ──

        public async Task<List<District>> GetAllDistrictsAsync()
        {
            return await _districtRepository.GetAll(tracking: false).ToListAsync();
        }

        public async Task<District> GetDistrictByIdAsync(Guid id)
        {
            return await _districtRepository.GetByIdAsync(id);
        }

        public async Task<List<District>> GetDistrictsByCityIdAsync(Guid cityId)
        {
            return await _districtRepository
                .GetWhere(d => d.CityId == cityId, tracking: false)
                .ToListAsync();
        }

        public async Task CreateDistrictAsync(District district)
        {
            district.Id = Guid.NewGuid();
            district.CreatedDate = DateTime.UtcNow;
            district.UpdatedDate = DateTime.UtcNow;

            await _districtRepository.AddAsync(district);
            await _districtRepository.SaveChangesAsync();
        }

        public async Task UpdateDistrictAsync(District district)
        {
            district.UpdatedDate = DateTime.UtcNow;

            _districtRepository.Update(district);
            await _districtRepository.SaveChangesAsync();
        }

        public async Task DeleteDistrictAsync(Guid id)
        {
            var district = await _districtRepository.GetByIdAsync(id);
            if (district == null)
                throw AppErrors.DistrictNotFound;

            _districtRepository.Remove(district);
            await _districtRepository.SaveChangesAsync();
        }
    }
}
