using System;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Address;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Common
{
    [ApiController]     
    [Route("api/[controller]")]
    [Authorize]
    public class AddressesController : ControllerBase
    {
        private readonly IAddressService _addressService;

        public AddressesController(IAddressService addressService)
        {
            _addressService = addressService;
        }

        // COUNTRIES
        [HttpGet("countries")]
        public async Task<IActionResult> GetAllCountries()
        {
            var result = await _addressService.GetAllCountriesAsync();
            return Ok(ApiResponse<List<CountryResponse>>.Success(result));
        }

        [HttpGet("countries/{id:guid}")]
        public async Task<IActionResult> GetCountryById(Guid id)
        {
            var result = await _addressService.GetCountryByIdAsync(id);
            return Ok(ApiResponse<CountryResponse>.Success(result));
        }

        [HttpPost("countries")]
        public async Task<IActionResult> CreateCountry([FromBody] CreateCountryRequest request)
        {
            var result = await _addressService.CreateCountryAsync(request);
            return Ok(ApiResponse<CountryResponse>.Created(result));
        }

        [HttpPost("countries/update/{id:guid}")]
        public async Task<IActionResult> UpdateCountry(Guid id, [FromBody] UpdateCountryRequest request)
        {
            await _addressService.UpdateCountryAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Ülke başarıyla güncellendi."));
        }

        [HttpPost("countries/delete/{id:guid}")]
        public async Task<IActionResult> DeleteCountry(Guid id)
        {
            await _addressService.DeleteCountryAsync(id);
            return Ok(ApiResponse<object>.NoContent("Ülke başarıyla silindi."));
        }

        // CITIES
        [HttpGet("cities")]
        public async Task<IActionResult> GetAllCities()
        {
            var result = await _addressService.GetAllCitiesAsync();
            return Ok(ApiResponse<List<CityResponse>>.Success(result));
        }

        [HttpGet("cities/{id:guid}")]
        public async Task<IActionResult> GetCityById(Guid id)
        {
            var result = await _addressService.GetCityByIdAsync(id);
            return Ok(ApiResponse<CityResponse>.Success(result));
        }

        [HttpGet("cities/by-country/{countryId:guid}")]
        public async Task<IActionResult> GetCitiesByCountryId(Guid countryId)
        {
            var result = await _addressService.GetCitiesByCountryIdAsync(countryId);
            return Ok(ApiResponse<List<CityResponse>>.Success(result));
        }

        [HttpPost("cities")]
        public async Task<IActionResult> CreateCity([FromBody] CreateCityRequest request)
        {
            var result = await _addressService.CreateCityAsync(request);
            return Ok(ApiResponse<CityResponse>.Created(result));
        }

        [HttpPost("cities/update/{id:guid}")]
        public async Task<IActionResult> UpdateCity(Guid id, [FromBody] UpdateCityRequest request)
        {
            await _addressService.UpdateCityAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şehir başarıyla güncellendi."));
        }

        [HttpPost("cities/delete/{id:guid}")]
        public async Task<IActionResult> DeleteCity(Guid id)
        {
            await _addressService.DeleteCityAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şehir başarıyla silindi."));
        }

        // DISTRICTS
        [HttpGet("districts")]
        public async Task<IActionResult> GetAllDistricts()
        {
            var result = await _addressService.GetAllDistrictsAsync();
            return Ok(ApiResponse<List<DistrictResponse>>.Success(result));
        }

        [HttpGet("districts/{id:guid}")]
        public async Task<IActionResult> GetDistrictById(Guid id)
        {
            var result = await _addressService.GetDistrictByIdAsync(id);
            return Ok(ApiResponse<DistrictResponse>.Success(result));
        }

        [HttpGet("districts/by-city/{cityId:guid}")]
        public async Task<IActionResult> GetDistrictsByCityId(Guid cityId)
        {
            var result = await _addressService.GetDistrictsByCityIdAsync(cityId);
            return Ok(ApiResponse<List<DistrictResponse>>.Success(result));
        }

        [HttpPost("districts")]
        public async Task<IActionResult> CreateDistrict([FromBody] CreateDistrictRequest request)
        {
            var result = await _addressService.CreateDistrictAsync(request);
            return Ok(ApiResponse<DistrictResponse>.Created(result));
        }

        [HttpPost("districts/update/{id:guid}")]
        public async Task<IActionResult> UpdateDistrict(Guid id, [FromBody] UpdateDistrictRequest request)
        {
            await _addressService.UpdateDistrictAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("İlçe başarıyla güncellendi."));
        }

        [HttpPost("districts/delete/{id:guid}")]
        public async Task<IActionResult> DeleteDistrict(Guid id)
        {
            await _addressService.DeleteDistrictAsync(id);
            return Ok(ApiResponse<object>.NoContent("İlçe başarıyla silindi."));
        }
    }
}
