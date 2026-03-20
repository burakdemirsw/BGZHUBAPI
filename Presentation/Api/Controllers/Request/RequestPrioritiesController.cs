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

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _requestPriorityService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<RequestPriorityResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _requestPriorityService.GetByIdAsync(id);
        return Ok(ApiResponse<RequestPriorityResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateRequestPriorityRequest request)
    {
        var data = await _requestPriorityService.CreateAsync(request);
        var response = ApiResponse<RequestPriorityResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateRequestPriorityRequest request)
    {
        await _requestPriorityService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Talep önceliği başarıyla güncellendi."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _requestPriorityService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Talep önceliği başarıyla silindi."));
    }
}
