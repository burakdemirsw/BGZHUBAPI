using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.SocialAssistant;
using Storefront.Application.Services;

namespace Api.Controllers.SocialAssistant;

/// <summary>
/// Panel: Sosyal Medya AI Asistanı. Instagram (ileride WhatsApp) mesajlarına AI cevabı; ürün araçları Web Sitesi AI Asistanı ile
/// ortaktır. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur. Mesajların kendisi ve cevapları Sohbetler'dedir (Inbox).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("SOCIAL_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class SocialAssistantController(ISocialAssistantSettingService settingService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Ayarlar, ürünlerin okunabileceği siteler ve bağlı sosyal medya hesapları (her birinde AI açık mı).</summary>
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<SocialAssistantSettingsResponse>>> GetSettingsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantSettingsResponse>.Success(await settingService.GetAsync(CurrentUserId, cancellationToken)));

    /// <summary>Ayarları kaydeder (ürün sitesi, çalışma şekli, mesaj, araçlar, yönlendirmeler, mesai saatleri).</summary>
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("settings/save")]
    public async Task<ActionResult<ApiResponse<SocialAssistantSettingsResponse>>> SaveSettingsAsync(
        [FromBody] SaveSocialAssistantSettingsRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantSettingsResponse>.Success(await settingService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Bir hesapta AI'ı açar / kapatır; açılınca yalnız sonra gelen mesajlara cevap yazılır.</summary>
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("channels/save")]
    public async Task<ActionResult<ApiResponse<SocialAssistantChannelResponse>>> SetChannelAsync(
        [FromBody] SetSocialAssistantChannelRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantChannelResponse>.Success(await settingService.SetChannelAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Asistanın cevap yazmadığı hesaplar.</summary>
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpGet("blocked-accounts")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SocialAssistantBlockedAccountResponse>>>> GetBlockedAccountsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<IReadOnlyList<SocialAssistantBlockedAccountResponse>>.Success(await settingService.GetBlockedAccountsAsync(CurrentUserId, cancellationToken)));

    /// <summary>Hesabı engeller: asistan bu hesabın mesajlarına cevap yazmaz, mesajlar temsilciye kalır.</summary>
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("blocked-accounts/add")]
    public async Task<ActionResult<ApiResponse<SocialAssistantBlockedAccountResponse>>> AddBlockedAccountAsync(
        [FromBody] AddSocialAssistantBlockedAccountRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantBlockedAccountResponse>.Success(await settingService.AddBlockedAccountAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Hesabın engelini kaldırır.</summary>
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("blocked-accounts/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> RemoveBlockedAccountAsync(Guid id, CancellationToken cancellationToken)
    {
        await settingService.RemoveBlockedAccountAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
