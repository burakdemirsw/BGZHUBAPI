using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription;

/// <summary>
/// Abonelik ve Kredi sepetinin hediye çekleri (Lisanslar &gt; Hediye Çekleri; yalnız Sistem Yöneticisi). Müşteri kodu sepette
/// yazar; indirimi SubscriptionCheckout hesaplar.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
public class SubscriptionVouchersController(ISubscriptionVoucherService service) : ControllerBase
{
    /// <summary>Bütün çekler, kullanım sayılarıyla.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<SubscriptionVoucherResponse>>>> Get(CancellationToken cancellationToken)
    {
        var data = await service.GetAllAsync(cancellationToken);
        return Ok(ApiResponse<List<SubscriptionVoucherResponse>>.Success(data, data.Count));
    }

    /// <summary>Çeki açar (Id boş) ya da kaydeder.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<SubscriptionVoucherResponse>>> Save(
        [FromBody] SaveSubscriptionVoucherRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<SubscriptionVoucherResponse>.Success(await service.SaveAsync(request, cancellationToken)));

    /// <summary>Kullanılmamış çeki siler.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<object>>> Delete([FromBody] DeleteSubscriptionVoucherRequest request, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(request.Id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Hediye çeki silindi."));
    }
}
