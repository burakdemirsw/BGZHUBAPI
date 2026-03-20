using Application.DTOs.Ai;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiController : ControllerBase
{
    private readonly IAiService _aiService;

    public AiController(IAiService aiService)
    {
        _aiService = aiService;
    }

    // ══════════════════════════════════════
    //  AI KNOWLEDGE
    // ══════════════════════════════════════

    [HttpGet("knowledge")]
    public async Task<IActionResult> GetPagedKnowledgeAsync([FromQuery] PaginationRequest request)
    {
        var data = await _aiService.GetPagedKnowledgeAsync(request);
        return Ok(ApiResponse<PagedResult<AiKnowledgeResponse>>.Success(data));
    }

    [HttpGet("knowledge/{id:guid}")]
    public async Task<IActionResult> GetKnowledgeByIdAsync(Guid id)
    {
        var data = await _aiService.GetKnowledgeByIdAsync(id);
        return Ok(ApiResponse<AiKnowledgeResponse>.Success(data));
    }

    [HttpGet("knowledge/by-assistant/{assistantId:guid}")]
    public async Task<IActionResult> GetKnowledgeByAssistantIdAsync(Guid assistantId)
    {
        var data = await _aiService.GetKnowledgeByAssistantIdAsync(assistantId);
        return Ok(ApiResponse<List<AiKnowledgeResponse>>.Success(data));
    }

    [HttpPost("knowledge")]
    public async Task<IActionResult> CreateKnowledgeAsync([FromBody] CreateAiKnowledgeRequest request)
    {
        var data = await _aiService.CreateKnowledgeAsync(request);
        var response = ApiResponse<AiKnowledgeResponse>.Created(data);
        return CreatedAtAction("GetKnowledgeById", new { id = data.Id }, response);
    }

    [HttpPost("update/knowledge/{id:guid}")]
    public async Task<IActionResult> UpdateKnowledgeAsync(Guid id, [FromBody] UpdateAiKnowledgeRequest request)
    {
        await _aiService.UpdateKnowledgeAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI bilgisi başarıyla güncellendi."));
    }

    [HttpPost("delete/knowledge/{id:guid}")]
    public async Task<IActionResult> DeleteKnowledgeAsync(Guid id)
    {
        await _aiService.DeleteKnowledgeAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI bilgisi başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  AI MESSAGE
    // ══════════════════════════════════════

    [HttpGet("messages")]
    public async Task<IActionResult> GetPagedMessagesAsync([FromQuery] PaginationRequest request)
    {
        var data = await _aiService.GetPagedMessagesAsync(request);
        return Ok(ApiResponse<PagedResult<AiMessageResponse>>.Success(data));
    }

    [HttpGet("messages/{id:guid}")]
    public async Task<IActionResult> GetMessageByIdAsync(Guid id)
    {
        var data = await _aiService.GetMessageByIdAsync(id);
        return Ok(ApiResponse<AiMessageResponse>.Success(data));
    }

    [HttpGet("messages/by-conversation/{conversationId:guid}")]
    public async Task<IActionResult> GetMessagesByConversationIdAsync(Guid conversationId)
    {
        var data = await _aiService.GetMessagesByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<AiMessageResponse>>.Success(data));
    }

    [HttpPost("messages")]
    public async Task<IActionResult> CreateMessageAsync([FromBody] CreateAiMessageRequest request)
    {
        var data = await _aiService.CreateMessageAsync(request);
        var response = ApiResponse<AiMessageResponse>.Created(data);
        return CreatedAtAction("GetMessageById", new { id = data.Id }, response);
    }

    [HttpPost("update/messages/{id:guid}")]
    public async Task<IActionResult> UpdateMessageAsync(Guid id, [FromBody] UpdateAiMessageRequest request)
    {
        await _aiService.UpdateMessageAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI mesajı başarıyla güncellendi."));
    }

    [HttpPost("delete/messages/{id:guid}")]
    public async Task<IActionResult> DeleteMessageAsync(Guid id)
    {
        await _aiService.DeleteMessageAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI mesajı başarıyla silindi."));
    }
}
