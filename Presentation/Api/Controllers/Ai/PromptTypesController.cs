using Ai.Application.DTOs.PromptType;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class PromptTypesController : ControllerBase
{
    private readonly IPromptTypeService _service;

    public PromptTypesController(IPromptTypeService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<PromptTypeResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<PromptTypeResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PromptTypeResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<PromptTypeResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<PromptTypeResponse>>> CreateAsync([FromBody] CreatePromptTypeRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<PromptTypeResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdatePromptTypeRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Prompt türü başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Prompt türü başarıyla silindi."));
    }
}
