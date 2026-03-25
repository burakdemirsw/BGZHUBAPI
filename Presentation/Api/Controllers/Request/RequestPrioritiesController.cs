using Application.DTOs.RequestPriority;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class RequestPrioritiesController : ControllerBase
{
    private readonly IRequestPriorityService _requestPriorityService;

    public RequestPrioritiesController(IRequestPriorityService requestPriorityService)
    {
        _requestPriorityService = requestPriorityService;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<RequestPriorityResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _requestPriorityService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<RequestPriorityResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<RequestPriorityResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _requestPriorityService.GetByIdAsync(id);
        return Ok(ApiResponse<RequestPriorityResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<RequestPriorityResponse>>> CreateAsync([FromBody] CreateRequestPriorityRequest request)
    {
        var data = await _requestPriorityService.CreateAsync(request);
        var response = ApiResponse<RequestPriorityResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateRequestPriorityRequest request)
    {
        await _requestPriorityService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Talep önceliği başarıyla güncellendi."));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _requestPriorityService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Talep önceliği başarıyla silindi."));
    }
}
