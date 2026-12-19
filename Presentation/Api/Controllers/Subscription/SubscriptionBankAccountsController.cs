using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription;

/// <summary>Lisans ve kredi ödemesinin havaleyle alındığı banka hesapları (Lisanslar &gt; Havale / EFT; yalnız Sistem Yöneticisi).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
public class SubscriptionBankAccountsController(ISubscriptionBankAccountService service) : ControllerBase
{
    /// <summary>Bütün hesaplar, pasifler dahil.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<SubscriptionBankAccountResponse>>>> Get(CancellationToken cancellationToken)
    {
        var data = await service.GetAllAsync(cancellationToken);
        return Ok(ApiResponse<List<SubscriptionBankAccountResponse>>.Success(data, data.Count));
    }

    /// <summary>Hesap listesinin tamamını kaydeder; listede olmayan hesap silinir.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<List<SubscriptionBankAccountResponse>>>> Save(
        [FromBody] SaveSubscriptionBankAccountsRequest request, CancellationToken cancellationToken)
    {
        var data = await service.SaveAsync(request, cancellationToken);
        return Ok(ApiResponse<List<SubscriptionBankAccountResponse>>.Success(data, data.Count));
    }
}
