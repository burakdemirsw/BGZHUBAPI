using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet'in Nebim araçları. Kayıtlar bütün firmalar için ortaktır (CompanyId boş) ve <c>execute</c> istekteki firmanın
/// Nebim'ine gider; bu yüzden uçların hepsi yalnız Sistem Yöneticisi'ne açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]")]
public class NebimQueriesController : ControllerBase
{
    private readonly INebimQueryCatalogService _catalogService;
    private readonly INebimToolRouter _toolRouter;

    public NebimQueriesController(
        INebimQueryCatalogService catalogService,
        INebimToolRouter toolRouter)
    {
        _catalogService = catalogService;
        _toolRouter = toolRouter;
    }

    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NebimQueryResponse>>>> GetByCompanyIdAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var data = await _catalogService.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<NebimQueryResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<NebimQueryResponse>>> CreateAsync([FromBody] CreateNebimQueryRequest request, CancellationToken cancellationToken)
    {
        var data = await _catalogService.CreateAsync(request);
        return Ok(ApiResponse<NebimQueryResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateNebimQueryRequest request, CancellationToken cancellationToken)
    {
        await _catalogService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Nebim query başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _catalogService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Nebim query başarıyla silindi."));
    }

    [HttpPost("parameters")]
    public async Task<ActionResult<ApiResponse<NebimQueryParameterResponse>>> CreateParameterAsync([FromBody] CreateNebimQueryParameterRequest request, CancellationToken cancellationToken)
    {
        var data = await _catalogService.CreateParameterAsync(request);
        return Ok(ApiResponse<NebimQueryParameterResponse>.Created(data));
    }

    [HttpPost("parameters/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateParameterAsync(Guid id, [FromBody] UpdateNebimQueryParameterRequest request, CancellationToken cancellationToken)
    {
        await _catalogService.UpdateParameterAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Nebim query parametresi başarıyla güncellendi."));
    }

    [HttpPost("parameters/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteParameterAsync(Guid id, CancellationToken cancellationToken)
    {
        await _catalogService.DeleteParameterAsync(id);
        return Ok(ApiResponse<object>.NoContent("Nebim query parametresi başarıyla silindi."));
    }

    [HttpPost("execute")]
    public async Task<ActionResult<ApiResponse<NebimToolExecutionResponse>>> ExecuteAsync([FromBody] NebimQueryExecutionRequest request, CancellationToken cancellationToken)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<NebimToolExecutionResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(request.ToolName))
            return BadRequest(ApiResponse<NebimToolExecutionResponse>.Fail("ToolName zorunludur.", 400));

        var data = await _toolRouter.ExecuteToolAsync(request.CompanyId, request.ToolName, request.ArgumentsJson, cancellationToken);
        return Ok(ApiResponse<NebimToolExecutionResponse>.Success(data));
    }
}
