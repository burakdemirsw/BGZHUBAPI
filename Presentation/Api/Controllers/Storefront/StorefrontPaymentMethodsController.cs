using Ai.Application.Services;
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
/// Panel: site chatbotunun sunduğu ödeme yöntemleri (Havale/EFT, Kapıda Ödeme, sitenin ödeme sayfasında kartla ödeme) ve
/// e-ticaret sitesindeki kodları.
/// Şirket istekte gelmez, oturumdaki kullanıcıdan okunur; widget kurulmadıysa STOREFRONT_002 döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontPaymentMethodsController(IStorefrontPaymentSettingsService paymentSettingsService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Ödeme yöntemleri ve şirketin eşlemeleri.</summary>
    [AiAction("storefront.get_payment_methods", AiAppActionKind.Read, "Sohbetten alınan siparişte sunulan ödeme yöntemleri ve kuralları (kapıda ödeme ücreti, üst sınır vb.).", MenuUrl = MenuUrls.StorefrontSettings)]
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var data = await paymentSettingsService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>.Success(data));
    }

    /// <summary>Eşlemeleri kaydeder ve güncel listeyi döner.</summary>
    [AiAction("storefront.save_payment_methods", AiAppActionKind.Change, "Sohbetten alınan siparişin ödeme yöntemlerini ve kurallarını kaydeder.", MenuUrl = MenuUrls.StorefrontSettings, CurrentValueAction = "storefront.get_payment_methods", Guidance = "Bugünkü ayarın tamamını gönder, yalnız istenen alanı değiştir.")]
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>>> SaveAsync(
        [FromBody] SaveStorefrontPaymentMappingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await paymentSettingsService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StorefrontPaymentMappingResponse>>.Success(data));
    }
}
