using Application.DTOs.AddressType;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AddressTypesController : ControllerBase
{
    private readonly IAddressTypeService _service;

    public AddressTypesController(IAddressTypeService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AddressTypeResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<AddressTypeResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateAddressTypeRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<AddressTypeResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateAddressTypeRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Adres türü başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Adres türü başarıyla silindi."));
    }
}
