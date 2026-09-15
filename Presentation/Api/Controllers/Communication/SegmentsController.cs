using Application.DTOs.Segment;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Communication;

/// <summary>
/// Segment (Müşteri Segmenti) CRUD işlemleri.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class SegmentsController : ControllerBase
{
    private readonly ISegmentService _segmentService;

    public SegmentsController(ISegmentService segmentService)
    {
        _segmentService = segmentService;
    }

    /// <summary>
    /// Segmentleri sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<SegmentResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

        var data = await _segmentService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<SegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre segment getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<SegmentResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _segmentService.GetByIdAsync(id);
        return Ok(ApiResponse<SegmentResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait segmentleri getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<SegmentResponse>>>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _segmentService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<SegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Şirkete ait segmentleri getirir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<SegmentResponse>>>> GetByCompanyIdAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var data = await _segmentService.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<SegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni segment oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<SegmentResponse>>> CreateAsync([FromBody] CreateSegmentRequest request, CancellationToken cancellationToken)
    {
        var data = await _segmentService.CreateAsync(request);
        var response = ApiResponse<SegmentResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Segmenti günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateSegmentRequest request, CancellationToken cancellationToken)
    {
        await _segmentService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Segment başarıyla güncellendi."));
    }

    /// <summary>
    /// Segmenti siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _segmentService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Segment başarıyla silindi."));
    }
}
