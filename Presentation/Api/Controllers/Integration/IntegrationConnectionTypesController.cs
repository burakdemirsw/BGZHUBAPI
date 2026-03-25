using Application.DTOs.IntegrationConnectionType;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class IntegrationConnectionTypesController : ControllerBase
{
    private readonly IIntegrationConnectionTypeService _service;

    public IntegrationConnectionTypesController(IIntegrationConnectionTypeService service)
    {
        _service = service;
    }

    //[HttpGet]
    //public async Task<ActionResult<ApiResponse<List<IntegrationConnectionTypeResponse>>>> GetAllAsync()
    //{
    //    var data = await _service.GetAllAsync();
    //    return Ok(ApiResponse<List<IntegrationConnectionTypeResponse>>.Success(data));
    //}

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<IntegrationConnectionTypeResponse>>>> GetPagedAsync([FromBody] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<IntegrationConnectionTypeResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<IntegrationConnectionTypeResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<IntegrationConnectionTypeResponse>.Success(data));
    }

    [HttpGet("by-code/{code}")]
    public async Task<ActionResult<ApiResponse<IntegrationConnectionTypeResponse>>> GetByCodeAsync(string code)
    {
        var data = await _service.GetByCodeAsync(code);
        return Ok(ApiResponse<IntegrationConnectionTypeResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<IntegrationConnectionTypeResponse>>> CreateAsync([FromBody] CreateIntegrationConnectionTypeRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<IntegrationConnectionTypeResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateIntegrationConnectionTypeRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Bağlantı türü başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Bağlantı türü başarıyla silindi."));
    }
}
