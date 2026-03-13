using Api.DTOs.Address;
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

    /// <summary>
    /// Tüm ülkeleri getirir.
    /// </summary>
    [HttpGet("countries")]
    public async Task<IActionResult> GetAllCountriesAsync()
    {
        var countries = await _addressService.GetAllCountriesAsync();

        var data = countries.Select(c => MapToCountryResponse(c)).ToList();

        return Ok(ApiResponse<List<CountryResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre ülke getirir.
    /// </summary>
    [HttpGet("countries/{id:guid}")]
    public async Task<IActionResult> GetCountryByIdAsync(Guid id)
    {
        var country = await _addressService.GetCountryByIdAsync(id);
        if (country is null)
            return NotFound(ApiResponse<CountryResponse>.NotFound("Ülke bulunamadı."));

        return Ok(ApiResponse<CountryResponse>.Success(MapToCountryResponse(country)));
    }

    /// <summary>
    /// Yeni ülke oluşturur.
    /// </summary>
    [HttpPost("countries")]
    public async Task<IActionResult> CreateCountryAsync([FromBody] CreateCountryRequest request)
    {
        var country = new Domain.Entities.Country
        {
            Name = request.Name,
            Code = request.Code,
            PhoneCode = request.PhoneCode
        };

        await _addressService.CreateCountryAsync(country);

        var data = MapToCountryResponse(country);
        var response = ApiResponse<CountryResponse>.Created(data);

        return CreatedAtAction(nameof(GetCountryByIdAsync), new { id = country.Id }, response);
    }

    /// <summary>
    /// Mevcut ülkeyi günceller.
    /// </summary>
    [HttpPut("countries/{id:guid}")]
    public async Task<IActionResult> UpdateCountryAsync(Guid id, [FromBody] UpdateCountryRequest request)
    {
        var country = await _addressService.GetCountryByIdAsync(id);
        if (country is null)
            return NotFound(ApiResponse<object>.NotFound("Ülke bulunamadı."));

        country.Name = request.Name;
        country.Code = request.Code;
        country.PhoneCode = request.PhoneCode;
        country.IsBlocked = request.IsBlocked;

        await _addressService.UpdateCountryAsync(country);

        return Ok(ApiResponse<object>.NoContent("Ülke başarıyla güncellendi."));
    }

    /// <summary>
    /// Ülkeyi siler.
    /// </summary>
    [HttpDelete("countries/{id:guid}")]
    public async Task<IActionResult> DeleteCountryAsync(Guid id)
    {
        var country = await _addressService.GetCountryByIdAsync(id);
        if (country is null)
            return NotFound(ApiResponse<object>.NotFound("Ülke bulunamadı."));

        await _addressService.DeleteCountryAsync(id);

        return Ok(ApiResponse<object>.NoContent("Ülke başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  CITY
    // ══════════════════════════════════════

    /// <summary>
    /// Tüm şehirleri getirir.
    /// </summary>
    [HttpGet("cities")]
    public async Task<IActionResult> GetAllCitiesAsync()
    {
        var cities = await _addressService.GetAllCitiesAsync();

        var data = cities.Select(c => MapToCityResponse(c)).ToList();

        return Ok(ApiResponse<List<CityResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre şehir getirir.
    /// </summary>
    [HttpGet("cities/{id:guid}")]
    public async Task<IActionResult> GetCityByIdAsync(Guid id)
    {
        var city = await _addressService.GetCityByIdAsync(id);
        if (city is null)
            return NotFound(ApiResponse<CityResponse>.NotFound("Şehir bulunamadı."));

        return Ok(ApiResponse<CityResponse>.Success(MapToCityResponse(city)));
    }

    /// <summary>
    /// Ülkeye ait şehirleri getirir.
    /// </summary>
    [HttpGet("countries/{countryId:guid}/cities")]
    public async Task<IActionResult> GetCitiesByCountryIdAsync(Guid countryId)
    {
        var cities = await _addressService.GetCitiesByCountryIdAsync(countryId);

        var data = cities.Select(c => MapToCityResponse(c)).ToList();

        return Ok(ApiResponse<List<CityResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni şehir oluşturur.
    /// </summary>
    [HttpPost("cities")]
    public async Task<IActionResult> CreateCityAsync([FromBody] CreateCityRequest request)
    {
        var city = new Domain.Entities.City
        {
            CountryId = request.CountryId,
            Name = request.Name,
            Code = request.Code
        };

        await _addressService.CreateCityAsync(city);

        var data = MapToCityResponse(city);
        var response = ApiResponse<CityResponse>.Created(data);

        return CreatedAtAction(nameof(GetCityByIdAsync), new { id = city.Id }, response);
    }

    /// <summary>
    /// Mevcut şehri günceller.
    /// </summary>
    [HttpPut("cities/{id:guid}")]
    public async Task<IActionResult> UpdateCityAsync(Guid id, [FromBody] UpdateCityRequest request)
    {
        var city = await _addressService.GetCityByIdAsync(id);
        if (city is null)
            return NotFound(ApiResponse<object>.NotFound("Şehir bulunamadı."));

        city.CountryId = request.CountryId;
        city.Name = request.Name;
        city.Code = request.Code;
        city.IsBlocked = request.IsBlocked;

        await _addressService.UpdateCityAsync(city);

        return Ok(ApiResponse<object>.NoContent("Şehir başarıyla güncellendi."));
    }

    /// <summary>
    /// Şehri siler.
    /// </summary>
    [HttpDelete("cities/{id:guid}")]
    public async Task<IActionResult> DeleteCityAsync(Guid id)
    {
        var city = await _addressService.GetCityByIdAsync(id);
        if (city is null)
            return NotFound(ApiResponse<object>.NotFound("Şehir bulunamadı."));

        await _addressService.DeleteCityAsync(id);

        return Ok(ApiResponse<object>.NoContent("Şehir başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  DISTRICT
    // ══════════════════════════════════════

    /// <summary>
    /// Tüm ilçeleri getirir.
    /// </summary>
    [HttpGet("districts")]
    public async Task<IActionResult> GetAllDistrictsAsync()
    {
        var districts = await _addressService.GetAllDistrictsAsync();

        var data = districts.Select(d => MapToDistrictResponse(d)).ToList();

        return Ok(ApiResponse<List<DistrictResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre ilçe getirir.
    /// </summary>
    [HttpGet("districts/{id:guid}")]
    public async Task<IActionResult> GetDistrictByIdAsync(Guid id)
    {
        var district = await _addressService.GetDistrictByIdAsync(id);
        if (district is null)
            return NotFound(ApiResponse<DistrictResponse>.NotFound("İlçe bulunamadı."));

        return Ok(ApiResponse<DistrictResponse>.Success(MapToDistrictResponse(district)));
    }

    /// <summary>
    /// Şehre ait ilçeleri getirir.
    /// </summary>
    [HttpGet("cities/{cityId:guid}/districts")]
    public async Task<IActionResult> GetDistrictsByCityIdAsync(Guid cityId)
    {
        var districts = await _addressService.GetDistrictsByCityIdAsync(cityId);

        var data = districts.Select(d => MapToDistrictResponse(d)).ToList();

        return Ok(ApiResponse<List<DistrictResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni ilçe oluşturur.
    /// </summary>
    [HttpPost("districts")]
    public async Task<IActionResult> CreateDistrictAsync([FromBody] CreateDistrictRequest request)
    {
        var district = new Domain.Entities.District
        {
            CityId = request.CityId,
            Name = request.Name
        };

        await _addressService.CreateDistrictAsync(district);

        var data = MapToDistrictResponse(district);
        var response = ApiResponse<DistrictResponse>.Created(data);

        return CreatedAtAction(nameof(GetDistrictByIdAsync), new { id = district.Id }, response);
    }

    /// <summary>
    /// Mevcut ilçeyi günceller.
    /// </summary>
    [HttpPut("districts/{id:guid}")]
    public async Task<IActionResult> UpdateDistrictAsync(Guid id, [FromBody] UpdateDistrictRequest request)
    {
        var district = await _addressService.GetDistrictByIdAsync(id);
        if (district is null)
            return NotFound(ApiResponse<object>.NotFound("İlçe bulunamadı."));

        district.CityId = request.CityId;
        district.Name = request.Name;
        district.IsBlocked = request.IsBlocked;

        await _addressService.UpdateDistrictAsync(district);

        return Ok(ApiResponse<object>.NoContent("İlçe başarıyla güncellendi."));
    }

    /// <summary>
    /// İlçeyi siler.
    /// </summary>
    [HttpDelete("districts/{id:guid}")]
    public async Task<IActionResult> DeleteDistrictAsync(Guid id)
    {
        var district = await _addressService.GetDistrictByIdAsync(id);
        if (district is null)
            return NotFound(ApiResponse<object>.NotFound("İlçe bulunamadı."));

        await _addressService.DeleteDistrictAsync(id);

        return Ok(ApiResponse<object>.NoContent("İlçe başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  MAPPING HELPERS
    // ══════════════════════════════════════

    private static CountryResponse MapToCountryResponse(Domain.Entities.Country c)
    {
        return new CountryResponse(c.Id, c.Name, c.Code, c.PhoneCode, c.IsBlocked, c.CreatedDate, c.UpdatedDate);
    }

    private static CityResponse MapToCityResponse(Domain.Entities.City c)
    {
        return new CityResponse(c.Id, c.CountryId, c.Name, c.Code, c.IsBlocked, c.CreatedDate, c.UpdatedDate);
    }

    private static DistrictResponse MapToDistrictResponse(Domain.Entities.District d)
    {
        return new DistrictResponse(d.Id, d.CityId, d.Name, d.IsBlocked, d.CreatedDate, d.UpdatedDate);
    }
}
