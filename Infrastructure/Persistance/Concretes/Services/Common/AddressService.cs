using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.DTOs.Address;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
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

        public async Task<List<CountryResponse>> GetAllCountriesAsync()
        {
            var items = await _countryRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(c => MapToCountryResponse(c)).ToList();
        }

        public async Task<CountryResponse> GetCountryByIdAsync(Guid id)
        {
            var country = await _countryRepository.GetByIdAsync(id);
            if (country is null)
                throw AppErrors.CountryNotFound;

            return MapToCountryResponse(country);
        }

        public async Task<CountryResponse> CreateCountryAsync(CreateCountryRequest request)
        {
            var country = new Country
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Code = request.Code,
                PhoneCode = request.PhoneCode,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _countryRepository.AddAsync(country);
            await _countryRepository.SaveChangesAsync();

            return MapToCountryResponse(country);
        }

        public async Task UpdateCountryAsync(Guid id, UpdateCountryRequest request)
        {
            var country = await _countryRepository.GetByIdAsync(id);
            if (country is null)
                throw AppErrors.CountryNotFound;

            country.Name = request.Name;
            country.Code = request.Code;
            country.PhoneCode = request.PhoneCode;
            country.IsBlocked = request.IsBlocked;
            country.UpdatedDate = DateTime.UtcNow;

            _countryRepository.Update(country);
            await _countryRepository.SaveChangesAsync();
        }

        public async Task DeleteCountryAsync(Guid id)
        {
            var country = await _countryRepository.GetByIdAsync(id);
            if (country is null)
                throw AppErrors.CountryNotFound;

            _countryRepository.Remove(country);
            await _countryRepository.SaveChangesAsync();
        }

        // ── City ──

        public async Task<List<CityResponse>> GetAllCitiesAsync()
        {
            var items = await _cityRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(c => MapToCityResponse(c)).ToList();
        }

        public async Task<CityResponse> GetCityByIdAsync(Guid id)
        {
            var city = await _cityRepository.GetByIdAsync(id);
            if (city is null)
                throw AppErrors.CityNotFound;

            return MapToCityResponse(city);
        }

        public async Task<List<CityResponse>> GetCitiesByCountryIdAsync(Guid countryId)
        {
            var items = await _cityRepository
                .GetWhere(c => c.CountryId == countryId, tracking: false)
                .ToListAsync();
            return items.Select(c => MapToCityResponse(c)).ToList();
        }

        public async Task<CityResponse> CreateCityAsync(CreateCityRequest request)
        {
            var city = new City
            {
                Id = Guid.NewGuid(),
                CountryId = request.CountryId,
                Name = request.Name,
                Code = request.Code,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _cityRepository.AddAsync(city);
            await _cityRepository.SaveChangesAsync();

            return MapToCityResponse(city);
        }

        public async Task UpdateCityAsync(Guid id, UpdateCityRequest request)
        {
            var city = await _cityRepository.GetByIdAsync(id);
            if (city is null)
                throw AppErrors.CityNotFound;

            city.CountryId = request.CountryId;
            city.Name = request.Name;
            city.Code = request.Code;
            city.IsBlocked = request.IsBlocked;
            city.UpdatedDate = DateTime.UtcNow;

            _cityRepository.Update(city);
            await _cityRepository.SaveChangesAsync();
        }

        public async Task DeleteCityAsync(Guid id)
        {
            var city = await _cityRepository.GetByIdAsync(id);
            if (city is null)
                throw AppErrors.CityNotFound;

            _cityRepository.Remove(city);
            await _cityRepository.SaveChangesAsync();
        }

        // ── District ──

        public async Task<List<DistrictResponse>> GetAllDistrictsAsync()
        {
            var items = await _districtRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(d => MapToDistrictResponse(d)).ToList();
        }

        public async Task<DistrictResponse> GetDistrictByIdAsync(Guid id)
        {
            var district = await _districtRepository.GetByIdAsync(id);
            if (district is null)
                throw AppErrors.DistrictNotFound;

            return MapToDistrictResponse(district);
        }

        public async Task<List<DistrictResponse>> GetDistrictsByCityIdAsync(Guid cityId)
        {
            var items = await _districtRepository
                .GetWhere(d => d.CityId == cityId, tracking: false)
                .ToListAsync();
            return items.Select(d => MapToDistrictResponse(d)).ToList();
        }

        public async Task<DistrictResponse> CreateDistrictAsync(CreateDistrictRequest request)
        {
            var district = new District
            {
                Id = Guid.NewGuid(),
                CityId = request.CityId,
                Name = request.Name,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _districtRepository.AddAsync(district);
            await _districtRepository.SaveChangesAsync();

            return MapToDistrictResponse(district);
        }

        public async Task UpdateDistrictAsync(Guid id, UpdateDistrictRequest request)
        {
            var district = await _districtRepository.GetByIdAsync(id);
            if (district is null)
                throw AppErrors.DistrictNotFound;

            district.CityId = request.CityId;
            district.Name = request.Name;
            district.IsBlocked = request.IsBlocked;
            district.UpdatedDate = DateTime.UtcNow;

            _districtRepository.Update(district);
            await _districtRepository.SaveChangesAsync();
        }

        public async Task DeleteDistrictAsync(Guid id)
        {
            var district = await _districtRepository.GetByIdAsync(id);
            if (district is null)
                throw AppErrors.DistrictNotFound;

            _districtRepository.Remove(district);
            await _districtRepository.SaveChangesAsync();
        }

        // ── Mapping ──

        private static CountryResponse MapToCountryResponse(Country c)
        {
            return new CountryResponse(c.Id, c.Name, c.Code, c.PhoneCode, c.IsBlocked, c.CreatedDate, c.UpdatedDate);
        }

        private static CityResponse MapToCityResponse(City c)
        {
            return new CityResponse(c.Id, c.CountryId, c.Name, c.Code, c.IsBlocked, c.CreatedDate, c.UpdatedDate);
        }

        private static DistrictResponse MapToDistrictResponse(District d)
        {
            return new DistrictResponse(d.Id, d.CityId, d.Name, d.IsBlocked, d.CreatedDate, d.UpdatedDate);
        }
    }
}