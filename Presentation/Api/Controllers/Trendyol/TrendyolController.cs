using Api.Common.Models;
using Application.DTOs.Integration;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Trendyol;

/// <summary>
/// Trendyol entegrasyon işlemleri controller'ı.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class TrendyolController : ControllerBase
{
    private readonly IIntegrationService _integrationService;
    private readonly ITrendyolService _trendyolService;

    public TrendyolController(
        IIntegrationService integrationService,
        ITrendyolService trendyolService)
    {
        _integrationService = integrationService;
        _trendyolService = trendyolService;
    }

    /// <summary>
    /// Trendyol entegrasyonunu bağlar.
    /// IntegrationUser, UserSocialMediaAccount, UserIntegrationUserSocialMediaAccount oluşturur.
    /// IntegrationProperties (SupplierId, ApiKey, ApiSecret) kaydeder.
    /// </summary>
    /// <param name="request">Trendyol bağlantı isteği</param>
    /// <returns>Oluşturulan kayıtların ID'leri</returns>
    [HttpPost("connect-trendyol")]
    public async Task<ActionResult<ApiResponse<ConnectTrendyolResponse>>> ConnectTrendyolAsync([FromBody] ConnectTrendyolRequest request)
    {
        var result = await _integrationService.ConnectTrendyolAsync(request);

        var testOk = await _trendyolService.TestTrendyolAsync(result.IntegrationUserId, request.CompanyId);
        if (!testOk)
        {
            await _integrationService.DeleteIntegrationUserAsync(result.IntegrationUserId);
            return BadRequest(ApiResponse<ConnectTrendyolResponse>.Fail("Trendyol bağlantı testi başarısız. Oluşturulan kayıtlar silindi.", 400));
        }

        return Ok(ApiResponse<ConnectTrendyolResponse>.Created(result));
    }

    /// <summary>
    /// Test endpoint: Trendyol bağlantısını kontrol eder.
    /// </summary>
    [HttpGet("test-connection")]
    public async Task<ActionResult<ApiResponse<bool>>> TestTrendyolAsync([FromQuery] Guid integrationUserId, [FromQuery] Guid companyId)
    {
        var ok = await _trendyolService.TestTrendyolAsync(integrationUserId, companyId);

        if (!ok)
            return BadRequest(ApiResponse<bool>.Fail("Trendyol bağlantı testi başarısız.", 400));

        return Ok(ApiResponse<bool>.Success(true));
    }
}
