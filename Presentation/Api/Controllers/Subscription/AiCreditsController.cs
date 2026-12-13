using System.Security.Claims;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription;

/// <summary>
/// AI kredisinin kuralları ve elle kredi ekleme (yalnız Sistem Yöneticisi). Müşteri kredisini Subscriptions/my ile görür,
/// SubscriptionCheckout ile yükler.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
public class AiCreditsController(IAiCreditSettingsService settingsService, IAiCreditAdminService adminService) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Kâr payı, kredi oranı, yükleme sınırları; hesap için güncel kur ve gerçek cevap maliyeti.</summary>
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<AiCreditSettingsResponse>>> GetSettings(CancellationToken cancellationToken) =>
        Ok(ApiResponse<AiCreditSettingsResponse>.Success(await settingsService.GetDetailAsync(cancellationToken)));

    /// <summary>Kredi ayarlarını kaydeder; yüklenmiş krediler değişmez, sonraki yüklemelerde geçerlidir.</summary>
    [HttpPost("settings")]
    public async Task<ActionResult<ApiResponse<object>>> SaveSettings([FromBody] SaveAiCreditSettingsRequest request, CancellationToken cancellationToken)
    {
        await settingsService.SaveAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Kredi ayarları kaydedildi."));
    }

    /// <summary>Şirkete kredi ekler: alınan ödeme karşılığı (tutar) ya da ücretsiz / düzeltme (kredi).</summary>
    [HttpPost("add")]
    public async Task<ActionResult<ApiResponse<object>>> Add([FromBody] AddAiCreditRequest request, CancellationToken cancellationToken)
    {
        await adminService.AddAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Kredi eklendi."));
    }
}
