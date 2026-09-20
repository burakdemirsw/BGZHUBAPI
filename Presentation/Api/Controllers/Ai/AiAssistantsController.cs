using Ai.Application.DTOs.AiAssistant;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiAssistantsController : ControllerBase
{
    private readonly IAiAssistantService _aiAssistantService;

    public AiAssistantsController(IAiAssistantService aiAssistantService)
    {
        _aiAssistantService = aiAssistantService;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiAssistantResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiAssistantService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiAssistantResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiAssistantResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiAssistantService.GetByIdAsync(id);
        return Ok(ApiResponse<AiAssistantResponse>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiAssistantResponse>>>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _aiAssistantService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<AiAssistantResponse>>.Success(data));
    }

    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiAssistantResponse>>>> GetByCompanyIdAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var data = await _aiAssistantService.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<AiAssistantResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiAssistantResponse>>> CreateAsync([FromBody] CreateAiAssistantRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiAssistantService.CreateAsync(request);
        var response = ApiResponse<AiAssistantResponse>.Created(data);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiAssistantRequest request, CancellationToken cancellationToken)
    {
        await _aiAssistantService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI asistan başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiAssistantService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI asistan başarıyla silindi."));
    }
}
