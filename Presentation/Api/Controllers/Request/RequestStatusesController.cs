using Application.DTOs.RequestStatus;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class RequestStatusesController : ControllerBase
{
    private readonly IRequestStatusService _requestStatusService;

    public RequestStatusesController(IRequestStatusService requestStatusService)
    {
        _requestStatusService = requestStatusService;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<RequestStatusResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _requestStatusService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<RequestStatusResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<RequestStatusResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _requestStatusService.GetByIdAsync(id);
        return Ok(ApiResponse<RequestStatusResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<RequestStatusResponse>>> CreateAsync([FromBody] CreateRequestStatusRequest request)
    {
        var data = await _requestStatusService.CreateAsync(request);
        var response = ApiResponse<RequestStatusResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateRequestStatusRequest request)
    {
        await _requestStatusService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Talep durumu başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _requestStatusService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Talep durumu başarıyla silindi."));
    }
}
