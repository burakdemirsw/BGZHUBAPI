    using Application.DTOs.IntegrationConnection;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class IntegrationConnectionsController : ControllerBase
{
    private readonly IIntegrationConnectionService _service;

    public IntegrationConnectionsController(IIntegrationConnectionService service)
    {
        _service = service;
    }

    [HttpGet("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<IntegrationConnectionResponse>>>> GetPagedAsync([FromQuery] PaginationRequest request)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("companyId zorunlu.", 400));
        }

        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<IntegrationConnectionResponse>>.Success(data));
    }

    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationConnectionResponse>>>> GetByCompanyIdAsync(Guid companyId)
    {
        var data = await _service.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<IntegrationConnectionResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<IntegrationConnectionResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<IntegrationConnectionResponse>.Success(data));
    }

    [HttpGet("by-integration-user/{integrationUserId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationConnectionResponse>>>> GetByIntegrationUserIdAsync(Guid integrationUserId)
    {
        var data = await _service.GetByIntegrationUserIdAsync(integrationUserId);
        return Ok(ApiResponse<List<IntegrationConnectionResponse>>.Success(data));
    }

    [HttpGet("by-type/{connectionTypeId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationConnectionResponse>>>> GetByConnectionTypeIdAsync(Guid connectionTypeId)
    {
        var data = await _service.GetByConnectionTypeIdAsync(connectionTypeId);
        return Ok(ApiResponse<List<IntegrationConnectionResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<IntegrationConnectionResponse>>> CreateAsync([FromBody] CreateIntegrationConnectionRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<IntegrationConnectionResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateIntegrationConnectionRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Bağlantı başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Bağlantı başarıyla silindi."));
    }
}
