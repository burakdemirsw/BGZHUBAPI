using Ai.Application.DTOs.AiToolGap;
using Application.DTOs.Common;
using Ai.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiToolGapsController : ControllerBase
{
    private readonly IAiToolGapService _aiToolGapService;

    public AiToolGapsController(IAiToolGapService aiToolGapService)
    {
        _aiToolGapService = aiToolGapService;
    }

    // ══════════════════════════════════════
    //  TOOL GAPS
    // ══════════════════════════════════════

    /// <summary>
    /// Tool yetersizlik kayıtlarını şirket/tür/extension/çözüm durumuna göre filtreleyip sayfalı listeler.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiToolGapResponse>>>> GetPagedAsync([FromBody] AiToolGapPagedRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiToolGapService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiToolGapResponse>>.Success(data));
    }

    /// <summary>
    /// Kaydı id ile getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiToolGapResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiToolGapService.GetByIdAsync(id);
        return Ok(ApiResponse<AiToolGapResponse>.Success(data));
    }

    /// <summary>
    /// Kaydı çözüldü/açık olarak işaretler ve çözüm notunu günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiToolGapRequest request, CancellationToken cancellationToken)
    {
        await _aiToolGapService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Tool yetersizlik kaydı başarıyla güncellendi."));
    }

    /// <summary>
    /// Kaydı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiToolGapService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Tool yetersizlik kaydı başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  TOOL GAP REASONS
    // ══════════════════════════════════════

    /// <summary>
    /// Tool yetersizlik türlerini ve kaydedilip kaydedilmediklerini listeler.
    /// </summary>
    [HttpGet("reasons")]
    public async Task<ActionResult<ApiResponse<List<AiToolGapReasonResponse>>>> GetReasonsAsync(CancellationToken cancellationToken)
    {
        var data = await _aiToolGapService.GetReasonsAsync();
        return Ok(ApiResponse<List<AiToolGapReasonResponse>>.Success(data));
    }

    /// <summary>
    /// Türün adını, açıklamasını, sırasını ve kaydedilip kaydedilmeyeceğini günceller.
    /// </summary>
    [HttpPost("reasons/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateReasonAsync(Guid id, [FromBody] UpdateAiToolGapReasonRequest request, CancellationToken cancellationToken)
    {
        await _aiToolGapService.UpdateReasonAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Tool yetersizlik türü başarıyla güncellendi."));
    }
}
