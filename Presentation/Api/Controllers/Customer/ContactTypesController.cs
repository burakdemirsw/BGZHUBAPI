using Application.DTOs.ContactType;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ContactTypesController : ControllerBase
{
    private readonly IContactTypeService _service;

    public ContactTypesController(IContactTypeService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ContactTypeResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<ContactTypeResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateContactTypeRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<ContactTypeResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateContactTypeRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("İletişim türü başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("İletişim türü başarıyla silindi."));
    }
}
