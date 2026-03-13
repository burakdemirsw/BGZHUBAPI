using Application.DTOs.AiAssistant;
using Api.Models;
using Application.Services;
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

    /// <summary>
    /// Tüm AI asistanlarını getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _aiAssistantService.GetAllAsync();
        return Ok(ApiResponse<List<AiAssistantResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre AI asistan getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _aiAssistantService.GetByIdAsync(id);
        return Ok(ApiResponse<AiAssistantResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait tüm AI asistanları getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _aiAssistantService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<AiAssistantResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait aktif AI asistanları getirir.
    /// </summary>
    [HttpGet("active/by-user/{userId:guid}")]
    public async Task<IActionResult> GetActiveByUserIdAsync(Guid userId)
    {
        var data = await _aiAssistantService.GetActiveByUserIdAsync(userId);
        return Ok(ApiResponse<List<AiAssistantResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcı + Slug ile AI asistan getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}/slug/{slug}")]
    public async Task<IActionResult> GetByUserIdAndSlugAsync(Guid userId, string slug)
    {
        var data = await _aiAssistantService.GetByUserIdAndSlugAsync(userId, slug);
        if (data is null)
            return Ok(ApiResponse<AiAssistantResponse>.NotFound("AI asistan bulunamadı."));

        return Ok(ApiResponse<AiAssistantResponse>.Success(data));
    }

    /// <summary>
    /// Yeni AI asistan oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateAiAssistantRequest request)
    {
        var data = await _aiAssistantService.CreateAsync(request);
        var response = ApiResponse<AiAssistantResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// AI asistanı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateAiAssistantRequest request)
    {
        await _aiAssistantService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI asistan başarıyla güncellendi."));
    }

    /// <summary>
    /// AI asistanı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _aiAssistantService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI asistan başarıyla silindi."));
    }

    /// <summary>
    /// AI asistanın aktiflik durumunu tersine çevirir.
    /// </summary>
    [HttpPost("{id:guid}/toggle-active")]
    public async Task<IActionResult> ToggleActiveAsync(Guid id)
    {
        await _aiAssistantService.ToggleActiveAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI asistan aktiflik durumu değiştirildi."));
    }
}
