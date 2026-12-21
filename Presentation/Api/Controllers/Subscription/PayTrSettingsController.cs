using System.Security.Claims;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription;

/// <summary>Lisans ve kredi ödemelerinin PayTR mağazası (Lisanslar &gt; Kartla Ödeme; yalnız Sistem Yöneticisi).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
public class PayTrSettingsController(IPayTrSettingsService service, IClientAppUrlResolver clientAppUrlResolver) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Kayıtlı ayarlar; parola ve gizli anahtar dönmez.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PayTrSettingsResponse>>> Get(CancellationToken cancellationToken) =>
        Ok(ApiResponse<PayTrSettingsResponse>.Success(await service.GetDetailAsync(cancellationToken)));

    /// <summary>Ayarları kaydeder; kartla ödeme açılıyorsa bilgiler önce PayTR'de denenir.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<PayTrSettingsResponse>>> Save([FromBody] SavePayTrSettingsRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PayTrSettingsResponse>.Success(await service.SaveAsync(
            request, CurrentUserId, ClientIp.Get(HttpContext)?.ToString(), clientAppUrlResolver.BuildUrl("/subscription"), cancellationToken)));

    /// <summary>
    /// Kart saklama ve otomatik yenilemeyi açar / kapatır. PayTR mağazaya Direkt API, kart saklama ve tekrarlayan ödeme yetkisi
    /// verdikten sonra açılır.
    /// </summary>
    [HttpPost("auto-renew")]
    public async Task<ActionResult<ApiResponse<PayTrSettingsResponse>>> SaveAutoRenew([FromBody] SaveAutoRenewSettingRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PayTrSettingsResponse>.Success(await service.SaveAutoRenewAsync(request, CurrentUserId, cancellationToken)));

    /// <summary>Deneme ortamını (PayTR olmadan ödeme) açar / kapatır; yalnız listedeki e-postalar kullanır.</summary>
    [HttpPost("simulation")]
    public async Task<ActionResult<ApiResponse<PayTrSettingsResponse>>> SaveSimulation([FromBody] SavePaymentSimulationRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PayTrSettingsResponse>.Success(await service.SaveSimulationAsync(request, CurrentUserId, cancellationToken)));
}
