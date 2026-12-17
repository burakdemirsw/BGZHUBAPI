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
[AiActionApp("Yapay Zekâ Ayarları")]
[Route("api/[controller]")]
public class AiChatVoiceController(
    IAiChatVoiceService voiceService,
    IAiChatVoiceSettingService voiceSettingService,
    IConversationService conversationService) : ControllerBase
{
    // En büyük kayıttan (AiChatVoiceOptions.MaxBytes) biraz büyük: sınırı az aşan kayıt anlaşılır mesaj alsın
    private const int MaxRequestSize = 6 * 1024 * 1024;

    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>
    /// Kullanıcının şirketinde sesle yazma ve sesli sohbet açılabilir mi (sunucu ayarı, yapay zekâ anahtarı ve şirketin Sesli
    /// Sohbet ayarı), sesli sohbetin sesi ve en uzun süresi.
    /// </summary>
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<AiChatVoiceStatus>>> GetStatusAsync(CancellationToken cancellationToken)
    {
        var companyId = await conversationService.GetUserCompanyIdAsync(UserId);
        return Ok(ApiResponse<AiChatVoiceStatus>.Success(await voiceService.GetStatusAsync(companyId, cancellationToken)));
    }

    /// <summary>Şirketin ses ayarı (AI Sohbet Ayarları → Sesli Sohbet), seçilebilen sesler ve kullanıcının değiştirip değiştiremeyeceği.</summary>
    [AiAction("ai_chat_voice_settings.get", AiAppActionKind.Read, "AI Sohbet’in sesli sohbet ayarları: sesli sohbet ve sesle yazma açık mı, konuşan ses, bir görüşmenin en uzun süresi.", MenuUrl = MenuUrls.AiChatSettings)]
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<AiChatVoiceSettingsResponse>>> GetSettingsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<AiChatVoiceSettingsResponse>.Success(await voiceSettingService.GetAsync(UserId, cancellationToken)));

    /// <summary>Şirketin ses ayarını kaydeder; yalnız Şirket Yöneticisi ve Sistem Yöneticisi.</summary>
    [AiAction("ai_chat_voice_settings.save", AiAppActionKind.Change, "AI Sohbet’in sesli sohbet ayarlarını şirket için kaydeder: sesli sohbet ve sesle yazma aç / kapa, konuşan ses, görüşme süresi.", MenuUrl = MenuUrls.AiChatSettings, CurrentValueAction = "ai_chat_voice_settings.get", Guidance = "Bugünkü değerlerin tamamını gönder, yalnız istenen alanı değiştir. voice: voices listesindeki id, boşsa genel ses. maxMinutes: 1 ile maxMinutesLimit arası dakika, boşsa genel süre. Kullanıcı sesli sohbette kendi sesini ayrıca seçebilir; voice yalnız seçmeyenlerde konuşur. Ayarı Şirket Yöneticisi değiştirir.")]
    [HttpPost("settings/save")]
    public async Task<ActionResult<ApiResponse<AiChatVoiceSettingsResponse>>> SaveSettingsAsync(
        [FromBody] SaveAiChatVoiceSettingsRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiChatVoiceSettingsResponse>.Success(await voiceSettingService.SaveAsync(UserId, request, cancellationToken)));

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
