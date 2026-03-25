using Application.DTOs.CustomerDescription;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class CustomerDescriptionsController : ControllerBase
{
    private readonly ICustomerDescriptionService _service;

    public CustomerDescriptionsController(ICustomerDescriptionService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<CustomerDescriptionResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<CustomerDescriptionResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerDescriptionResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<CustomerDescriptionResponse>.Success(data));
    }

    [HttpGet("by-customer/{customerId:guid}")]
    public async Task<ActionResult<ApiResponse<List<CustomerDescriptionResponse>>>> GetByCustomerIdAsync(Guid customerId)
    {
        var data = await _service.GetByCustomerIdAsync(customerId);
        return Ok(ApiResponse<List<CustomerDescriptionResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CustomerDescriptionResponse>>> CreateAsync([FromBody] CreateCustomerDescriptionRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<CustomerDescriptionResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateCustomerDescriptionRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Müşteri açıklaması başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Müşteri açıklaması başarıyla silindi."));
    }
}
