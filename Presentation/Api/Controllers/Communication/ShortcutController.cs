using Application.DTOs.Shortcut;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ShortcutController : ControllerBase
{
    private readonly IShortcutService _shortcutService;

    public ShortcutController(IShortcutService shortcutService)
    {
        _shortcutService = shortcutService;
    }

    // ══════════════════════════════════════
    //  SHORTCUT TYPE
    // ══════════════════════════════════════

    [HttpPost("types/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ShortcutTypeResponse>>>> GetShortcutTypesPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

        var data = await _shortcutService.GetShortcutTypesPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ShortcutTypeResponse>>.Success(data));
    }

    [HttpGet("types/{id:guid}")]
    public async Task<ActionResult<ApiResponse<ShortcutTypeResponse>>> GetShortcutTypeByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.GetShortcutTypeByIdAsync(id);
        return Ok(ApiResponse<ShortcutTypeResponse>.Success(data));
    }

    [HttpGet("types/by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ShortcutTypeResponse>>>> GetShortcutTypesByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.GetShortcutTypesByUserIdAsync(userId);
        return Ok(ApiResponse<List<ShortcutTypeResponse>>.Success(data));
    }

    [HttpPost("types")]
    public async Task<ActionResult<ApiResponse<ShortcutTypeResponse>>> CreateShortcutTypeAsync([FromBody] CreateShortcutTypeRequest request, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.CreateShortcutTypeAsync(request);
        return Ok(ApiResponse<ShortcutTypeResponse>.Created(data));
    }

    [HttpPost("types/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateShortcutTypeAsync(Guid id, [FromBody] UpdateShortcutTypeRequest request, CancellationToken cancellationToken)
    {
        await _shortcutService.UpdateShortcutTypeAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kısayol tipi başarıyla güncellendi."));
    }

    [HttpPost("types/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteShortcutTypeAsync(Guid id, CancellationToken cancellationToken)
    {
        await _shortcutService.DeleteShortcutTypeAsync(id);
        return Ok(ApiResponse<object>.NoContent("Kısayol tipi başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  SHORTCUT
    // ══════════════════════════════════════

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ShortcutResponse>>>> GetShortcutsPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

        var data = await _shortcutService.GetShortcutsPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ShortcutResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ShortcutResponse>>> GetShortcutByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.GetShortcutByIdAsync(id);
        return Ok(ApiResponse<ShortcutResponse>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ShortcutResponse>>>> GetShortcutsByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.GetShortcutsByUserIdAsync(userId);
        return Ok(ApiResponse<List<ShortcutResponse>>.Success(data));
    }

    [HttpGet("by-type/{typeId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ShortcutResponse>>>> GetShortcutsByTypeIdAsync(Guid typeId, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.GetShortcutsByTypeIdAsync(typeId);
        return Ok(ApiResponse<List<ShortcutResponse>>.Success(data));
    }

    [HttpGet("shared")]
    public async Task<ActionResult<ApiResponse<List<ShortcutResponse>>>> GetSharedShortcutsAsync(CancellationToken cancellationToken)
    {
        var data = await _shortcutService.GetSharedShortcutsAsync();
        return Ok(ApiResponse<List<ShortcutResponse>>.Success(data));
    }

    [HttpGet("by-shortcode/{userId:guid}/{shortCode}")]
    public async Task<ActionResult<ApiResponse<ShortcutResponse>>> GetShortcutByShortCodeAsync(Guid userId, string shortCode, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.GetShortcutByShortCodeAsync(userId, shortCode);
        if (data is null)
            return NotFound(ApiResponse<object>.Fail("Kısayol bulunamadı.", 404));

        return Ok(ApiResponse<ShortcutResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ShortcutResponse>>> CreateShortcutAsync([FromBody] CreateShortcutRequest request, CancellationToken cancellationToken)
    {
        var data = await _shortcutService.CreateShortcutAsync(request);
        return Ok(ApiResponse<ShortcutResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateShortcutAsync(Guid id, [FromBody] UpdateShortcutRequest request, CancellationToken cancellationToken)
    {
        await _shortcutService.UpdateShortcutAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kısayol başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteShortcutAsync(Guid id, CancellationToken cancellationToken)
    {
        await _shortcutService.DeleteShortcutAsync(id);
        return Ok(ApiResponse<object>.NoContent("Kısayol başarıyla silindi."));
    }
}
