using Api.Common;
using System.Security.Claims;
using Ai.Application.DTOs.AiAppAnswer;
using Ai.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI uygulamalarının cevap kuralları (AI Ayarları ekranı): internette arama, düşünme düzeyi ve soru başına sınırlar. Şirket
/// token'daki kullanıcının şirketidir; kimin hangi ayarı değiştirebileceğini servis denetler.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AiActionApp("Yapay Zekâ Ayarları")]
[Route("api/[controller]")]
public class AiAppAnswerSettingsController : ControllerBase
{
    private readonly IAiAppAnswerSettingService _answerSettingService;

    public AiAppAnswerSettingsController(IAiAppAnswerSettingService answerSettingService)
    {
        _answerSettingService = answerSettingService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Genel ayar, şirketin ayarı ve geçerli değerler.</summary>
    [AiAction("ai_answer_settings.get", AiAppActionKind.Read, "AI Sohbet’in cevap kuralları: internette arama, düşünme düzeyi, soru başına sınırlar (genel ayar, şirketin ayarı, geçerli değer).", MenuUrl = MenuUrls.AiChatSettings, Guidance = "appCode: AI_CHAT.")]
    [HttpPost("get")]
    public async Task<ActionResult<ApiResponse<AiAppAnswerSettingsResponse>>> GetAsync([FromBody] AiAppAnswerSettingsRequest request, CancellationToken cancellationToken)
    {
        var data = await _answerSettingService.GetAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<AiAppAnswerSettingsResponse>.Success(data));
    }

    /// <summary>Soru sorarken seçilebilen düşünme düzeyleri.</summary>
    [HttpPost("efforts")]
    public async Task<ActionResult<ApiResponse<AiAnswerEffortOptions>>> GetEffortsAsync([FromBody] AiAppAnswerSettingsRequest request, CancellationToken cancellationToken)
    {
        var data = await _answerSettingService.GetEffortOptionsAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<AiAnswerEffortOptions>.Success(data));
    }

    /// <summary>Ayarı kaydeder; değerler boşsa kayıt silinir. Genel ayar yalnız Sistem Yöneticisi'ne, şirketinki yöneticilere açıktır.</summary>
    [AiAction("ai_answer_settings.save", AiAppActionKind.Change, "AI Sohbet’in cevap kurallarını şirket için kaydeder; values boşsa şirketin ayarı silinir, genel ayar geçer.", MenuUrl = MenuUrls.AiChatSettings, CurrentValueAction = "ai_answer_settings.get", Guidance = "appCode: AI_CHAT, isGeneral: false (genel ayar yalnız Sistem Yöneticisi’ne açıktır). Bugünkü değerlerin tamamını gönder, yalnız istenen alanı değiştir. Şirketin ayarını yöneticiler değiştirir.")]
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<AiAppAnswerSettingsResponse>>> SaveAsync([FromBody] SaveAiAppAnswerSettingsRequest request, CancellationToken cancellationToken)
    {
        var data = await _answerSettingService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<AiAppAnswerSettingsResponse>.Success(data));
    }
}
