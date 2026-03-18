using Application.DTOs.Shortcut;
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

    [HttpGet("types")]
    public async Task<IActionResult> GetAllShortcutTypesAsync()
    {
        var data = await _shortcutService.GetAllShortcutTypesAsync();
        return Ok(ApiResponse<List<ShortcutTypeResponse>>.Success(data));
    }

    [HttpGet("types/{id:guid}")]
    public async Task<IActionResult> GetShortcutTypeByIdAsync(Guid id)
    {
        var data = await _shortcutService.GetShortcutTypeByIdAsync(id);
        return Ok(ApiResponse<ShortcutTypeResponse>.Success(data));
    }

    [HttpGet("types/by-user/{userId:guid}")]
    public async Task<IActionResult> GetShortcutTypesByUserIdAsync(Guid userId)
    {
        var data = await _shortcutService.GetShortcutTypesByUserIdAsync(userId);
        return Ok(ApiResponse<List<ShortcutTypeResponse>>.Success(data));
    }

    [HttpPost("types")]
    public async Task<IActionResult> CreateShortcutTypeAsync([FromBody] CreateShortcutTypeRequest request)
    {
        var data = await _shortcutService.CreateShortcutTypeAsync(request);
        var response = ApiResponse<ShortcutTypeResponse>.Created(data);
        return CreatedAtAction(nameof(GetShortcutTypeByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("types/update/{id:guid}")]
    public async Task<IActionResult> UpdateShortcutTypeAsync(Guid id, [FromBody] UpdateShortcutTypeRequest request)
    {
        await _shortcutService.UpdateShortcutTypeAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kısayol tipi başarıyla güncellendi."));
    }

    [HttpPost("types/delete/{id:guid}")]
    public async Task<IActionResult> DeleteShortcutTypeAsync(Guid id)
    {
        await _shortcutService.DeleteShortcutTypeAsync(id);
        return Ok(ApiResponse<object>.NoContent("Kısayol tipi başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  SHORTCUT
    // ══════════════════════════════════════

    [HttpGet]
    public async Task<IActionResult> GetAllShortcutsAsync()
    {
        var data = await _shortcutService.GetAllShortcutsAsync();
        return Ok(ApiResponse<List<ShortcutResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetShortcutByIdAsync(Guid id)
    {
        var data = await _shortcutService.GetShortcutByIdAsync(id);
        return Ok(ApiResponse<ShortcutResponse>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetShortcutsByUserIdAsync(Guid userId)
    {
        var data = await _shortcutService.GetShortcutsByUserIdAsync(userId);
        return Ok(ApiResponse<List<ShortcutResponse>>.Success(data));
    }

    [HttpGet("by-type/{typeId:guid}")]
    public async Task<IActionResult> GetShortcutsByTypeIdAsync(Guid typeId)
    {
        var data = await _shortcutService.GetShortcutsByTypeIdAsync(typeId);
        return Ok(ApiResponse<List<ShortcutResponse>>.Success(data));
    }

    [HttpGet("shared")]
    public async Task<IActionResult> GetSharedShortcutsAsync()
    {
        var data = await _shortcutService.GetSharedShortcutsAsync();
        return Ok(ApiResponse<List<ShortcutResponse>>.Success(data));
    }

    [HttpGet("by-shortcode/{userId:guid}/{shortCode}")]
    public async Task<IActionResult> GetShortcutByShortCodeAsync(Guid userId, string shortCode)
    {
        var data = await _shortcutService.GetShortcutByShortCodeAsync(userId, shortCode);
        if (data is null)
            return NotFound(ApiResponse<object>.Fail("Kısayol bulunamadı.", 404));

        return Ok(ApiResponse<ShortcutResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateShortcutAsync([FromBody] CreateShortcutRequest request)
    {
        var data = await _shortcutService.CreateShortcutAsync(request);
        var response = ApiResponse<ShortcutResponse>.Created(data);
        return CreatedAtAction(nameof(GetShortcutByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateShortcutAsync(Guid id, [FromBody] UpdateShortcutRequest request)
    {
        await _shortcutService.UpdateShortcutAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kısayol başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteShortcutAsync(Guid id)
    {
        await _shortcutService.DeleteShortcutAsync(id);
        return Ok(ApiResponse<object>.NoContent("Kısayol başarıyla silindi."));
    }
}
