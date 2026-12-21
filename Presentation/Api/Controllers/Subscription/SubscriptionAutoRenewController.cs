using System.Security.Claims;
using Api.Common.Models;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription;

/// <summary>
/// Lisansların otomatik yenilenmesi ve şirketin kayıtlı kartı (Abonelik ve Kredi). Kart, lisans kartla alınırken "Kartım
/// kaydedilsin" seçilince kaydedilir; burada yalnız silinir. Yalnız Şirket Yöneticisi değiştirir.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
public class SubscriptionAutoRenewController(ISubscriptionAutoRenewService autoRenew, ISubscriptionCardService cards) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Lisansın otomatik yenilemesini açar / kapatır; açmak için kayıtlı kart gerekir.</summary>
    [HttpPost("set/{subscriptionId:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> Set(Guid subscriptionId, [FromBody] SetAutoRenewRequest request, CancellationToken cancellationToken)
    {
        await autoRenew.SetAsync(CurrentUserId, subscriptionId, request.IsEnabled, cancellationToken);
        return Ok(ApiResponse<bool>.Success(request.IsEnabled));
    }

    /// <summary>Kayıtlı kartı PayTR'den ve bizden siler; şirketin bütün otomatik yenilemeleri kapanır.</summary>
    [HttpPost("card/delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCard(CancellationToken cancellationToken)
    {
        await cards.DeleteAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
