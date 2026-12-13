using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Payment;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: site chatbotunun sunduğu ödeme yöntemleri (Havale/EFT, Kapıda Ödeme, kartla ödeme), e-ticaret sitesindeki kodları
/// ve kartlı ödemenin geçeceği PayTR hesabı.
/// Şirket istekte gelmez, oturumdaki kullanıcıdan okunur; widget kurulmadıysa STOREFRONT_002 döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class StorefrontPaymentMethodsController(
    IStorefrontPaymentSettingsService paymentSettingsService,
    IStorefrontPaymentAccountService paymentAccountService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Ödeme yöntemleri ve şirketin eşlemeleri.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var data = await paymentSettingsService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>.Success(data));
    }

    /// <summary>Eşlemeleri kaydeder ve güncel listeyi döner.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>>> SaveAsync(
        [FromBody] SaveStorefrontPaymentMappingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await paymentSettingsService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>.Success(data));
    }

    /// <summary>Mağazanın PayTR hesabı; parola ve gizli anahtar dönmez.</summary>
    [HttpGet("card-account")]
    public async Task<ActionResult<ApiResponse<StorefrontPaymentAccountResponse>>> GetCardAccountAsync(CancellationToken cancellationToken)
    {
        var data = await paymentAccountService.GetAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<StorefrontPaymentAccountResponse>.Success(data));
    }

    /// <summary>PayTR bilgilerini doğrular ve kaydeder; boş gelen parola / gizli anahtar değişmez.</summary>
    [HttpPost("card-account/save")]
    public async Task<ActionResult<ApiResponse<StorefrontPaymentAccountResponse>>> SaveCardAccountAsync(
        [FromBody] SaveStorefrontPaymentAccountRequest request,
        CancellationToken cancellationToken)
    {
        var data = await paymentAccountService.SaveAsync(CurrentUserId, request, ClientIp.Get(HttpContext)?.ToString(), cancellationToken);
        return Ok(ApiResponse<StorefrontPaymentAccountResponse>.Success(data));
    }
}
