using Api.Common.Models;
using Api.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.OperationLog;
using Wms.Application.Services;

namespace Api.Controllers.Wms;

/// <summary>
/// Tüm WMS modüllerinin işlem günlüğü (sipariş aktarımı, fatura, stok, iade). Kayıtlar servislerce
/// yazılır; bu uç yalnızca okur.
/// </summary>
[CompanyAccessRequired]
[Route("api/wms/operation-logs")]
public class WmsOperationLogsController : WmsControllerBase
{
    private readonly IWmsOperationLogService _service;

    public WmsOperationLogsController(IWmsOperationLogService service)
    {
        _service = service;
    }

    /// <summary>
    /// Günlüğü filtreleyerek sayfalar. Modül, seviye, aşama, kod, extension, belge ve tarih filtreleri
    /// birlikte kullanılabilir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<WmsOperationLogPage>>> GetPaged([FromBody] WmsOperationLogQuery query, CancellationToken cancellationToken)
    {
        var data = await _service.GetPagedAsync(query, cancellationToken);
        return Ok(ApiResponse<WmsOperationLogPage>.Success(data, data.TotalCount));
    }
}
