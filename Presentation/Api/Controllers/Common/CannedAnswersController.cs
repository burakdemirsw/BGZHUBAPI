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
[Route("api/[controller]")]
public class CannedAnswersController(ICannedAnswerService cannedAnswerService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Kullanıcının şirketinin o uygulamadaki hazır cevapları (pasifler dahil), aktifler önce.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<CannedAnswerResponse>>>> GetListAsync([FromBody] CannedAnswerListRequest request, CancellationToken cancellationToken)
    {
        var data = await cannedAnswerService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<CannedAnswerResponse>>.Success(data));
    }

    /// <summary>Hazır cevap ekler; kısayol şirketin aynı uygulamasında tekil.</summary>
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<CannedAnswerResponse>>> CreateAsync([FromBody] CreateCannedAnswerRequest request, CancellationToken cancellationToken)
    {
        var data = await cannedAnswerService.CreateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<CannedAnswerResponse>.Success(data));
    }

    /// <summary>Hazır cevabı günceller (aktif / pasif dahil).</summary>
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
