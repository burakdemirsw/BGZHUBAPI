using Ai.Application.DTOs.Tag;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class TagsController : ControllerBase
{
    private readonly ITagService _service;

    public TagsController(ITagService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<TagResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<TagResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<TagResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<TagResponse>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<TagResponse>>>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<TagResponse>>.Success(data));
    }

    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<TagResponse>>>> GetByCompanyIdAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<TagResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<TagResponse>>> CreateAsync([FromBody] CreateTagRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<TagResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateTagRequest request, CancellationToken cancellationToken)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Etiket başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Etiket başarıyla silindi."));
    }
}
