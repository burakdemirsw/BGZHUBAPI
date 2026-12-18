using Api.Common;
using Ai.Application.Services;
using System.Security.Claims;
using Api.Common.Models;
using Application.DTOs.CannedAnswer;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Hazır cevaplar: cevap alanında "/" + kısayol ile eklenen metinler, bütün uygulamalarda tek uç. Uygulama istek gövdesinde
/// gelir (lisansı serviste denetlenir); şirket istekten alınmaz, token'daki kullanıcının şirketidir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AiActionApp("Hazır Cevaplar")]
[Route("api/[controller]")]
public class CannedAnswersController(ICannedAnswerService cannedAnswerService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Kullanıcının şirketinin o uygulamadaki hazır cevapları (pasifler dahil), aktifler önce.</summary>
    [AiAction("canned_answers.list", AiAppActionKind.Read, "Bir uygulamanın hazır cevapları (başlık, kısayol, metin, aktif mi).", Guidance = "appCode: MARKETPLACE_QUESTIONS (Soru & Cevap Merkezi), STOREFRONT_ASSISTANT (Web Sitesi AI Asistanı) ya da SOCIAL_ASSISTANT (Sosyal Medya AI Asistanı).")]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<CannedAnswerResponse>>>> GetListAsync([FromBody] CannedAnswerListRequest request, CancellationToken cancellationToken)
    {
        var data = await cannedAnswerService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<CannedAnswerResponse>>.Success(data));
    }

    /// <summary>Hazır cevap ekler; kısayol şirketin aynı uygulamasında tekil.</summary>
    [AiAction("canned_answers.create", AiAppActionKind.Change, "Hazır cevap ekler (başlık, kısayol, cevap metni).", Guidance = "appCode: MARKETPLACE_QUESTIONS, STOREFRONT_ASSISTANT ya da SOCIAL_ASSISTANT. Kısayol uygulamada tekildir, yalnız harf, rakam ve tire içerir. Soru & Cevap’ta cevap en az 10 karakterdir.")]
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<CannedAnswerResponse>>> CreateAsync([FromBody] CreateCannedAnswerRequest request, CancellationToken cancellationToken)
    {
        var data = await cannedAnswerService.CreateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<CannedAnswerResponse>.Success(data));
    }

    /// <summary>Hazır cevabı günceller (aktif / pasif dahil).</summary>
    [AiAction("canned_answers.update", AiAppActionKind.Change, "Hazır cevabı değiştirir ya da aktif / pasif yapar.", CurrentValueAction = "canned_answers.list", Guidance = "Bugünkü kaydın bütün alanlarını gönder, yalnız istenen alanı değiştir.")]
    [HttpPost("update")]
    public async Task<ActionResult<ApiResponse<CannedAnswerResponse>>> UpdateAsync([FromBody] UpdateCannedAnswerRequest request, CancellationToken cancellationToken)
    {
        var data = await cannedAnswerService.UpdateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<CannedAnswerResponse>.Success(data));
    }

    /// <summary>Hazır cevabı siler.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync([FromBody] CannedAnswerIdRequest request, CancellationToken cancellationToken)
    {
        await cannedAnswerService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
