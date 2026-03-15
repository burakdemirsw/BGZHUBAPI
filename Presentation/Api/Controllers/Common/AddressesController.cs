using Application.DTOs.Address;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AddressesController : ControllerBase
{
    private readonly IAddressService _addressService;

    public AddressesController(IAddressService addressService)
    {
        _addressService = addressService;
    }

    // ══════════════════════════════════════
    //  COUNTRY
    // ══════════════════════════════════════

    [HttpGet("countries")]
    public async Task<IActionResult> GetAllCountriesAsync()
    {
        var data = await _addressService.GetAllCountriesAsync();
        return Ok(ApiResponse<List<CountryResponse>>.Success(data));
    }

    [HttpGet("countries/{id:guid}")]
    public async Task<IActionResult> GetCountryByIdAsync(Guid id)
    {
        var data = await _addressService.GetCountryByIdAsync(id);
        return Ok(ApiResponse<CountryResponse>.Success(data));
    }

    [HttpPost("countries")]
    public async Task<IActionResult> CreateCountryAsync([FromBody] CreateCountryRequest request)
    {
        var data = await _addressService.CreateCountryAsync(request);
        var response = ApiResponse<CountryResponse>.Created(data);
        return CreatedAtAction("GetCountryById", new { id = data.Id }, response);
    }

    [HttpPost("update/countries/{id:guid}")]
    public async Task<IActionResult> UpdateCountryAsync(Guid id, [FromBody] UpdateCountryRequest request)
    {
        await _addressService.UpdateCountryAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Ülke başarıyla güncellendi."));
    }

    [HttpPost("delete/countries/{id:guid}")]
    public async Task<IActionResult> DeleteCountryAsync(Guid id)
    {
        await _addressService.DeleteCountryAsync(id);
        return Ok(ApiResponse<object>.NoContent("Ülke başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  CITY
    // ══════════════════════════════════════

    [HttpGet("cities")]
    public async Task<IActionResult> GetAllCitiesAsync()
    {
        var data = await _addressService.GetAllCitiesAsync();
        return Ok(ApiResponse<List<CityResponse>>.Success(data));
    }

    [HttpGet("cities/{id:guid}")]
    public async Task<IActionResult> GetCityByIdAsync(Guid id)
    {
        var data = await _addressService.GetCityByIdAsync(id);
        return Ok(ApiResponse<CityResponse>.Success(data));
    }

    [HttpGet("countries/{countryId:guid}/cities")]
    public async Task<IActionResult> GetCitiesByCountryIdAsync(Guid countryId)
    {
        var data = await _addressService.GetCitiesByCountryIdAsync(countryId);
        return Ok(ApiResponse<List<CityResponse>>.Success(data));
    }

    [HttpPost("cities")]
    public async Task<IActionResult> CreateCityAsync([FromBody] CreateCityRequest request)
    {
        var data = await _addressService.CreateCityAsync(request);
        var response = ApiResponse<CityResponse>.Created(data);
        return CreatedAtAction("GetCityById", new { id = data.Id }, response);
    }

    [HttpPost("update/cities/{id:guid}")]
    public async Task<IActionResult> UpdateCityAsync(Guid id, [FromBody] UpdateCityRequest request)
    {
        await _addressService.UpdateCityAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Şehir başarıyla güncellendi."));
    }

    [HttpPost("delete/cities/{id:guid}")]
    public async Task<IActionResult> DeleteCityAsync(Guid id)
    {
        await _addressService.DeleteCityAsync(id);
        return Ok(ApiResponse<object>.NoContent("Şehir başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  DISTRICT
    // ══════════════════════════════════════

    [HttpGet("districts")]
    public async Task<IActionResult> GetAllDistrictsAsync()
    {
        var data = await _addressService.GetAllDistrictsAsync();
        return Ok(ApiResponse<List<DistrictResponse>>.Success(data));
    }

    [HttpGet("districts/{id:guid}")]
    public async Task<IActionResult> GetDistrictByIdAsync(Guid id)
    {
        var data = await _addressService.GetDistrictByIdAsync(id);
        return Ok(ApiResponse<DistrictResponse>.Success(data));
    }

    [HttpGet("cities/{cityId:guid}/districts")]
    public async Task<IActionResult> GetDistrictsByCityIdAsync(Guid cityId)
    {
        var data = await _addressService.GetDistrictsByCityIdAsync(cityId);
        return Ok(ApiResponse<List<DistrictResponse>>.Success(data));
    }

    [HttpPost("districts")]
    public async Task<IActionResult> CreateDistrictAsync([FromBody] CreateDistrictRequest request)
    {
        var data = await _addressService.CreateDistrictAsync(request);
        var response = ApiResponse<DistrictResponse>.Created(data);
        return CreatedAtAction("GetDistrictById", new { id = data.Id }, response);
    }

    [HttpPost("update/districts/{id:guid}")]
    public async Task<IActionResult> UpdateDistrictAsync(Guid id, [FromBody] UpdateDistrictRequest request)
    {
        await _addressService.UpdateDistrictAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("İlçe başarıyla güncellendi."));
    }

    [HttpPost("delete/districts/{id:guid}")]
    public async Task<IActionResult> DeleteDistrictAsync(Guid id)
    {
        await _addressService.DeleteDistrictAsync(id);
        return Ok(ApiResponse<object>.NoContent("İlçe başarıyla silindi."));
    }
}
