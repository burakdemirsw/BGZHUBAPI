using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Nebim;
using Application.Services.Nebim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NebimQueriesController : ControllerBase
{
    private readonly INebimQueryCatalogService _catalogService;
    private readonly INebimToolRouter _toolRouter;

    public NebimQueriesController(INebimQueryCatalogService catalogService, INebimToolRouter toolRouter)
    {
        _catalogService = catalogService;
        _toolRouter = toolRouter;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<NebimQueryResponse>>>> GetPagedAsync([FromBody] PaginationRequest request)
    {
        var data = await _catalogService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<NebimQueryResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<NebimQueryResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _catalogService.GetByIdAsync(id);
        return Ok(ApiResponse<NebimQueryResponse>.Success(data));
    }

    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NebimQueryResponse>>>> GetByCompanyIdAsync(Guid companyId)
    {
        var data = await _catalogService.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<NebimQueryResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<NebimQueryResponse>>> CreateAsync([FromBody] CreateNebimQueryRequest request)
    {
        var data = await _catalogService.CreateAsync(request);
        return Ok(ApiResponse<NebimQueryResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateNebimQueryRequest request)
    {
        await _catalogService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Nebim query başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _catalogService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Nebim query başarıyla silindi."));
    }

    [HttpGet("parameters/by-query/{nebimQueryId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NebimQueryParameterResponse>>>> GetParametersByQueryIdAsync(Guid nebimQueryId)
    {
        var data = await _catalogService.GetParametersByQueryIdAsync(nebimQueryId);
        return Ok(ApiResponse<List<NebimQueryParameterResponse>>.Success(data));
    }

    [HttpPost("parameters")]
    public async Task<ActionResult<ApiResponse<NebimQueryParameterResponse>>> CreateParameterAsync([FromBody] CreateNebimQueryParameterRequest request)
    {
        var data = await _catalogService.CreateParameterAsync(request);
        return Ok(ApiResponse<NebimQueryParameterResponse>.Created(data));
    }

    [HttpPost("parameters/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateParameterAsync(Guid id, [FromBody] UpdateNebimQueryParameterRequest request)
    {
        await _catalogService.UpdateParameterAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Nebim query parametresi başarıyla güncellendi."));
    }

    [HttpPost("parameters/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteParameterAsync(Guid id)
    {
        await _catalogService.DeleteParameterAsync(id);
        return Ok(ApiResponse<object>.NoContent("Nebim query parametresi başarıyla silindi."));
    }

    [HttpPost("execute")]
    public async Task<ActionResult<ApiResponse<NebimToolExecutionResponse>>> ExecuteAsync([FromBody] NebimQueryExecutionRequest request)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<NebimToolExecutionResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(request.ToolName))
            return BadRequest(ApiResponse<NebimToolExecutionResponse>.Fail("ToolName zorunludur.", 400));

        var data = await _toolRouter.ExecuteToolAsync(request.CompanyId, request.ToolName, request.ArgumentsJson, request.ConversationId);
        return Ok(ApiResponse<NebimToolExecutionResponse>.Success(data));
    }
}
