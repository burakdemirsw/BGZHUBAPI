using System.Security.Claims;
using Ai.Application.DTOs.Ai;
using Api.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiController : ControllerBase
{
    private readonly IAiService _aiService;
    private readonly IConversationService _conversationService;

    public AiController(
        IAiService aiService,
        IConversationService conversationService)
    {
        _aiService = aiService;
        _conversationService = conversationService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    // ══════════════════════════════════════
    //  AI MESSAGE
    // ══════════════════════════════════════

    /// <summary>
    /// Konuşmanın AI mesajları. Konuşma kullanıcının şirketine ait olmalıdır (başka şirketinki bulunamadı döner); dolar
    /// maliyeti gönderilmez, maliyeti Sistem Yöneticisi AI Kullanımı'nda görür.
    /// </summary>
    [HttpGet("messages/by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiMessageResponse>>>> GetMessagesByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        await _conversationService.GetAccessibleConversationCompanyIdAsync(CurrentUserId, conversationId);
        var data = await _aiService.GetMessagesByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<AiMessageResponse>>.Success(data.Select(m => m with { CostUsd = null }).ToList()));
    }
}
