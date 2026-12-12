using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription;

/// <summary>Aylık AI cevap hakkı bitince alınan ek paketler (dbo.AiQuotaPacks).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
public class AiQuotaPacksController(IAiQuotaPackService service) : ControllerBase
{
    /// <summary>Satıştaki ek paketler.</summary>
    [HttpGet("active")]
    public async Task<ActionResult<ApiResponse<List<AiQuotaPackResponse>>>> GetActive(CancellationToken cancellationToken)
    {
        var data = await service.GetListAsync(onlyActive: true, cancellationToken);
        return Ok(ApiResponse<List<AiQuotaPackResponse>>.Success(data, data.Count));
    }

    /// <summary>Bütün ek paketler (pasifler dahil).</summary>
    [SystemAdminRequired]
    [HttpGet("list")]
    public async Task<ActionResult<ApiResponse<List<AiQuotaPackResponse>>>> GetList(CancellationToken cancellationToken)
    {
        var data = await service.GetListAsync(onlyActive: false, cancellationToken);
        return Ok(ApiResponse<List<AiQuotaPackResponse>>.Success(data, data.Count));
    }

    /// <summary>Ek paket ekler (Id boş) ya da düzeltir.</summary>
    [SystemAdminRequired]
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<AiQuotaPackResponse>>> Save([FromBody] SaveAiQuotaPackRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<AiQuotaPackResponse>.Success(await service.SaveAsync(request, cancellationToken)));

    /// <summary>Satın alınmamış ek paketi siler.</summary>
    [SystemAdminRequired]
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Ek AI paketi silindi."));
    }
}
