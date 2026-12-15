using System.Security.Claims;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet listesinin bölümleri. Bölümler kişiye özeldir: kullanıcı token'dan alınır, yalnız kendi bölümlerini görür ve
/// değiştirir. Sohbeti bölüme taşıma ve sabitleme <see cref="ConversationsController"/>'dadır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class ConversationSectionsController(IConversationOrganizerService organizerService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Kullanıcının bölümleri, eklendikleri sırayla.</summary>
    [HttpGet("list")]
    public async Task<ActionResult<ApiResponse<List<ConversationSectionResponse>>>> GetListAsync(CancellationToken cancellationToken)
    {
        var data = await organizerService.GetSectionsAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<ConversationSectionResponse>>.Success(data));
    }

    /// <summary>Bölüm ekler.</summary>
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<ConversationSectionResponse>>> CreateAsync([FromBody] SaveConversationSectionRequest request, CancellationToken cancellationToken)
    {
        var data = await organizerService.CreateSectionAsync(CurrentUserId, request.Name, cancellationToken);
        return Ok(ApiResponse<ConversationSectionResponse>.Success(data));
    }

    /// <summary>Bölümün adını değiştirir.</summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationSectionResponse>>> UpdateAsync(Guid id, [FromBody] SaveConversationSectionRequest request, CancellationToken cancellationToken)
    {
        var data = await organizerService.RenameSectionAsync(CurrentUserId, id, request.Name, cancellationToken);
        return Ok(ApiResponse<ConversationSectionResponse>.Success(data));
    }

    /// <summary>Bölümü siler; içindeki sohbetler silinmez, bölümsüz kalır.</summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await organizerService.DeleteSectionAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Bölüm silindi."));
    }
}
