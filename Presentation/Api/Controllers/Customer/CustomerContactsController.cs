using Application.DTOs.CustomerContact;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class CustomerContactsController : ControllerBase
{
    private readonly ICustomerContactService _service;

    public CustomerContactsController(ICustomerContactService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<CustomerContactResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<CustomerContactResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerContactResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<CustomerContactResponse>.Success(data));
    }

    [HttpGet("by-customer/{customerId:guid}")]
    public async Task<ActionResult<ApiResponse<List<CustomerContactResponse>>>> GetByCustomerIdAsync(Guid customerId)
    {
        var data = await _service.GetByCustomerIdAsync(customerId);
        return Ok(ApiResponse<List<CustomerContactResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CustomerContactResponse>>> CreateAsync([FromBody] CreateCustomerContactRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<CustomerContactResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateCustomerContactRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Müşteri iletişim bilgisi başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Müşteri iletişim bilgisi başarıyla silindi."));
    }
}
