using System.Security.Claims;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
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
    private readonly IAiChatService _aiChatService;
    private readonly IAiRequestLogFineTuneService _aiRequestLogFineTuneService;
    private readonly IConversationService _conversationService;

    public AiController(
        IAiService aiService,
        IAiChatService aiChatService,
        IAiRequestLogFineTuneService aiRequestLogFineTuneService,
        IConversationService conversationService)
    {
        _aiService = aiService;
        _aiChatService = aiChatService;
        _aiRequestLogFineTuneService = aiRequestLogFineTuneService;
        _conversationService = conversationService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    // ══════════════════════════════════════
    //  AI MESSAGE
    // ══════════════════════════════════════

    [HttpPost("messages/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiMessageResponse>>>> GetPagedMessagesAsync([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiService.GetPagedMessagesAsync(request);
        return Ok(ApiResponse<PagedResult<AiMessageResponse>>.Success(data));
    }

    [HttpGet("messages/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiMessageResponse>>> GetMessageByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiService.GetMessageByIdAsync(id);
        return Ok(ApiResponse<AiMessageResponse>.Success(data));
    }

    [HttpGet("messages/by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiMessageResponse>>>> GetMessagesByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _aiService.GetMessagesByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<AiMessageResponse>>.Success(data));
    }

    [HttpPost("messages")]
    public async Task<ActionResult<ApiResponse<AiMessageResponse>>> CreateMessageAsync([FromBody] CreateAiMessageRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiService.CreateMessageAsync(request);
        var response = ApiResponse<AiMessageResponse>.Created(data);
        return CreatedAtAction("GetMessageById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Konuşmaya AI yanıtı üretir. İstekteki CompanyId / UserId kullanılmaz: kullanıcı token'dan, şirket kullanıcının
    /// şirketinden gelir ve konuşma bu şirkete ait olmalıdır (AI, log ve kota başka şirket adına çalışmaz).
    /// </summary>
    [HttpPost("chat/completions")]
    public async Task<ActionResult<ApiResponse<AiChatResponse>>> ChatCompletionsAsync([FromBody] AiChatRequest request, CancellationToken cancellationToken)
    {
        if (request.ConversationId == Guid.Empty)
            return BadRequest(ApiResponse<AiChatResponse>.Fail("ConversationId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(ApiResponse<AiChatResponse>.Fail("Message zorunludur.", 400));

        var userId = CurrentUserId;
        var companyId = await _conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var response = await _aiChatService.SendMessageAsync(request with { CompanyId = companyId, UserId = userId }, cancellationToken);
        return Ok(ApiResponse<AiChatResponse>.Success(response));
    }

    /// <summary>
    /// Şirketin AI loglarından Qwen ince ayar veri seti hazırlar (yalnız Sistem Yöneticisi: loglarda müşteri verisi var).
    /// </summary>
    [HttpPost("chat/fine-tune/qwen/prepare")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<AiRequestLogFineTunePrepareResponse>>> PrepareQwenFineTuneDatasetAsync([FromBody] AiRequestLogFineTunePrepareRequest request, CancellationToken cancellationToken)
    {
        if (request is null)
            return BadRequest(ApiResponse<AiRequestLogFineTunePrepareResponse>.Fail("Request body zorunludur.", 400));

        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<AiRequestLogFineTunePrepareResponse>.Fail("CompanyId zorunludur.", 400));

        if (request.Take.HasValue && request.Take.Value <= 0)
            return BadRequest(ApiResponse<AiRequestLogFineTunePrepareResponse>.Fail("Take değeri 0'dan büyük olmalıdır.", 400));

        var response = await _aiRequestLogFineTuneService.PrepareQwenDatasetAsync(request);
        return Ok(ApiResponse<AiRequestLogFineTunePrepareResponse>.Success(response));
    }

    [HttpPost("update/messages/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateMessageAsync(Guid id, [FromBody] UpdateAiMessageRequest request, CancellationToken cancellationToken)
    {
        await _aiService.UpdateMessageAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI mesajı başarıyla güncellendi."));
    }

    [HttpPost("delete/messages/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteMessageAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiService.DeleteMessageAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI mesajı başarıyla silindi."));
    }
}
