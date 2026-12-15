using System.Security.Claims;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet cevabının maille gönderilmesi (cevabın altındaki "Mail ile gönder"). Şirket token'daki kullanıcıdan, mailin metni
/// mesajın kaydından okunur; istemciden yalnız alıcılar, konu ve not alınır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class AiChatMailsController(IAiChatMailService mailService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Cevabı alıcılara gönderir; cevapta liste varsa bütün kayıtlarıyla Excel olarak eklenir.</summary>
    [HttpPost("send")]
    public async Task<ActionResult<ApiResponse<AiChatMailResponse>>> SendAsync([FromBody] SendAiChatAnswerMailRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiChatMailResponse>.Success(await mailService.SendAnswerAsync(CurrentUserId, request, cancellationToken)));
}
