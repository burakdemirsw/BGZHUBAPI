using Ai.Application.DTOs.ConversationType;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationTypesController : ControllerBase
{
    private readonly IConversationTypeService _service;

    public ConversationTypesController(IConversationTypeService service)
    {
        _service = service;
    }

    /// <summary>
    /// Konuşma türlerini sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationTypeResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationTypeResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre konuşma türü getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationTypeResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationTypeResponse>.Success(data));
    }

    /// <summary>
    /// Yeni konuşma türü oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ConversationTypeResponse>>> CreateAsync([FromBody] CreateConversationTypeRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<ConversationTypeResponse>.Created(data));
    }

    /// <summary>
    /// Konuşma türünü günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateConversationTypeRequest request, CancellationToken cancellationToken)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Konuşma türü başarıyla güncellendi."));
    }

    /// <summary>
    /// Konuşma türünü siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma türü başarıyla silindi."));
    }
}
