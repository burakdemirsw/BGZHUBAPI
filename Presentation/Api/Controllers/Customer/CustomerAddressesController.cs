using Application.DTOs.CustomerAddress;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class CustomerAddressesController : ControllerBase
{
    private readonly ICustomerAddressService _service;

    public CustomerAddressesController(ICustomerAddressService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<CustomerAddressResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<CustomerAddressResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerAddressResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<CustomerAddressResponse>.Success(data));
    }

    [HttpGet("by-customer/{customerId:guid}")]
    public async Task<ActionResult<ApiResponse<List<CustomerAddressResponse>>>> GetByCustomerIdAsync(Guid customerId)
    {
        var data = await _service.GetByCustomerIdAsync(customerId);
        return Ok(ApiResponse<List<CustomerAddressResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CustomerAddressResponse>>> CreateAsync([FromBody] CreateCustomerAddressRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<CustomerAddressResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateCustomerAddressRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Müşteri adresi başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Müşteri adresi başarıyla silindi."));
    }
}
