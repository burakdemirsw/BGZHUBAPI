using Application.DTOs.ConversationFavorite;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Konuşma favorileri yönetimi API'si.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationFavoritesController : ControllerBase
{
    private readonly IConversationFavoriteService _service;

    public ConversationFavoritesController(IConversationFavoriteService service)
    {
        _service = service;
    }

    /// <summary>
    /// Tüm favorileri getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _service.GetAllAsync();
        return Ok(ApiResponse<List<ConversationFavoriteResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre favori getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationFavoriteResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait favorileri getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<ConversationFavoriteResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmayı favorileyen kullanıcıları getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<IActionResult> GetByConversationIdAsync(Guid conversationId)
    {
        var data = await _service.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ConversationFavoriteResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmanın favorilerde olup olmadığını kontrol eder.
    /// </summary>
    [HttpGet("check/{userId:guid}/{conversationId:guid}")]
    public async Task<IActionResult> IsFavoriteAsync(Guid userId, Guid conversationId)
    {
        var isFavorite = await _service.IsFavoriteAsync(userId, conversationId);
        return Ok(ApiResponse<bool>.Success(isFavorite));
    }

    /// <summary>
    /// Konuşmayı favorilere ekler.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> AddFavoriteAsync([FromBody] AddFavoriteRequest request)
    {
        var data = await _service.AddFavoriteAsync(request);
        return Ok(ApiResponse<ConversationFavoriteResponse>.Created(data));
    }

    /// <summary>
    /// Birden fazla konuşmayı favorilere toplu ekler.
    /// </summary>
    [HttpPost("bulk")]
    public async Task<IActionResult> AddFavoritesAsync([FromBody] AddFavoritesRequest request)
    {
        await _service.AddFavoritesAsync(request);
        return Ok(ApiResponse<object>.NoContent("Konuşmalar favorilere başarıyla eklendi."));
    }

    /// <summary>
    /// Konuşmayı favorilerden çıkarır.
    /// </summary>
    [HttpPost("delete/{userId:guid}/{conversationId:guid}")]
    public async Task<IActionResult> RemoveFavoriteAsync(Guid userId, Guid conversationId)
    {
        await _service.RemoveFavoriteAsync(userId, conversationId);
        return Ok(ApiResponse<object>.NoContent("Konuşma favorilerden başarıyla çıkarıldı."));
    }

    /// <summary>
    /// Kullanıcının tüm favorilerini temizler.
    /// </summary>
    [HttpPost("clear-user/{userId:guid}")]
    public async Task<IActionResult> RemoveAllFavoritesByUserIdAsync(Guid userId)
    {
        await _service.RemoveAllFavoritesByUserIdAsync(userId);
        return Ok(ApiResponse<object>.NoContent("Kullanıcının tüm favorileri başarıyla temizlendi."));
    }

    /// <summary>
    /// Konuşmanın tüm favori ilişkilerini kaldırır.
    /// </summary>
    [HttpPost("clear-conversation/{conversationId:guid}")]
    public async Task<IActionResult> RemoveAllFavoritesByConversationIdAsync(Guid conversationId)
    {
        await _service.RemoveAllFavoritesByConversationIdAsync(conversationId);
        return Ok(ApiResponse<object>.NoContent("Konuşmanın tüm favori ilişkileri başarıyla kaldırıldı."));
    }
}
