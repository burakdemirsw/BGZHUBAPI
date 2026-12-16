using System.Security.Claims;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet'te ses. Canlı sesli sohbet: tarayıcı OpenAI'ın gerçek zamanlı ses modeline bu API'nin açtığı görüşmeyle bağlanır
/// (harcama sunucudan izlenip krediden düşer). Sesle yazma: konuşulan metin yazıya dökülür.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class AiChatVoiceController(
    IAiChatVoiceService voiceService,
    IConversationService conversationService) : ControllerBase
{
    // En büyük kayıttan (AiChatVoiceOptions.MaxBytes) biraz büyük: sınırı az aşan kayıt anlaşılır mesaj alsın
    private const int MaxRequestSize = 6 * 1024 * 1024;

    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Sesli sohbet açılabilir mi (konuşmayı yazıya dökecek yapay zekâ tanımlı mı) ve bir konuşmanın en uzun süresi.</summary>
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<AiChatVoiceStatus>>> GetStatusAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<AiChatVoiceStatus>.Success(await voiceService.GetStatusAsync(cancellationToken)));

    /// <summary>Konuşulan soruyu yazıya döker; anlaşılamadıysa metin boş döner. AI kredisinden düşer.</summary>
    [HttpPost("transcribe")]
    [RequestSizeLimit(MaxRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSize)]
    public async Task<ActionResult<ApiResponse<AiChatVoiceTranscript>>> TranscribeAsync(
        [FromForm] TranscribeAiChatVoiceFormRequest request, CancellationToken cancellationToken)
    {
        if (request.File is not { Length: > 0 } file)
            throw AppErrors.AiChatVoiceInvalid;

        var companyId = await conversationService.GetUserCompanyIdAsync(UserId);
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        var text = await voiceService.TranscribeAsync(
            companyId, UserId, new AiChatVoiceClip(buffer.ToArray(), request.DurationSeconds), cancellationToken);
        return Ok(ApiResponse<AiChatVoiceTranscript>.Success(new AiChatVoiceTranscript(text)));
    }

    /// <summary>
    /// Canlı sesli sohbeti başlatır: tarayıcının WebRTC bağlantı teklifi (SDP) OpenAI'a iletilir, cevabı döner. Kullanıcının
    /// açık görüşmesi varsa kapanır. Görüşmenin harcaması AI kredisinden düşer.
    /// </summary>
    [HttpPost("live")]
    public async Task<ActionResult<ApiResponse<AiChatLiveVoiceCall>>> StartLiveAsync(
        [FromBody] StartAiChatLiveVoiceRequest request, CancellationToken cancellationToken)
    {
        var companyId = await conversationService.GetUserCompanyIdAsync(UserId);
        var call = await voiceService.StartLiveAsync(companyId, UserId, request, cancellationToken);
        return Ok(ApiResponse<AiChatLiveVoiceCall>.Success(call));
    }

    /// <summary>Kullanıcının canlı görüşmesini kapatır (yalnız kendi görüşmesini).</summary>
    [HttpPost("live/{callId}/end")]
    public async Task<ActionResult<ApiResponse<bool>>> EndLiveAsync(string callId, CancellationToken cancellationToken)
    {
        await voiceService.EndLiveAsync(UserId, callId, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}

/// <summary>Konuşulan soru: kayıt ve tarayıcının ölçtüğü süresi (saniye).</summary>
public class TranscribeAiChatVoiceFormRequest
{
    public IFormFile? File { get; set; }
    public int DurationSeconds { get; set; }
}
