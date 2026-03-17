using Application.DTOs.Segment;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Müşteri-Segment ilişki yönetimi.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class CustomerSegmentsController : ControllerBase
{
    private readonly ICustomerSegmentService _customerSegmentService;

    public CustomerSegmentsController(ICustomerSegmentService customerSegmentService)
    {
        _customerSegmentService = customerSegmentService;
    }

    /// <summary>
    /// Müşteriye ait segmentleri getirir.
    /// </summary>
    [HttpGet("by-customer/{customerId:guid}")]
    public async Task<IActionResult> GetByCustomerIdAsync(Guid customerId)
    {
        var data = await _customerSegmentService.GetByCustomerIdAsync(customerId);
        return Ok(ApiResponse<List<CustomerSegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Segmente ait müşteri ilişkilerini getirir.
    /// </summary>
    [HttpGet("by-segment/{segmentId:guid}")]
    public async Task<IActionResult> GetBySegmentIdAsync(Guid segmentId)
    {
        var data = await _customerSegmentService.GetBySegmentIdAsync(segmentId);
        return Ok(ApiResponse<List<CustomerSegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Müşteriyi segmente ekler.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> AddCustomerToSegmentAsync([FromBody] AddCustomerToSegmentRequest request)
    {
        var data = await _customerSegmentService.AddCustomerToSegmentAsync(request);
        return Ok(ApiResponse<CustomerSegmentResponse>.Created(data));
    }

    /// <summary>
    /// Birden fazla müşteriyi segmente toplu ekler.
    /// </summary>
    [HttpPost("bulk")]
    public async Task<IActionResult> AddCustomersToSegmentAsync([FromBody] AddCustomersToSegmentRequest request)
    {
        await _customerSegmentService.AddCustomersToSegmentAsync(request);
        return Ok(ApiResponse<object>.NoContent("Müşteriler segmente başarıyla eklendi."));
    }

    /// <summary>
    /// Müşteriyi segmentten çıkarır.
    /// </summary>
    [HttpPost("delete/{customerId:guid}/{segmentId:guid}")]
    public async Task<IActionResult> RemoveCustomerFromSegmentAsync(Guid customerId, Guid segmentId)
    {
        await _customerSegmentService.RemoveCustomerFromSegmentAsync(customerId, segmentId);
        return Ok(ApiResponse<object>.NoContent("Müşteri segmentten başarıyla çıkarıldı."));
    }

    /// <summary>
    /// Segmentteki tüm müşterileri çıkarır.
    /// </summary>
    [HttpPost("clear-segment/{segmentId:guid}")]
    public async Task<IActionResult> RemoveAllCustomersFromSegmentAsync(Guid segmentId)
    {
        await _customerSegmentService.RemoveAllCustomersFromSegmentAsync(segmentId);
        return Ok(ApiResponse<object>.NoContent("Segmentteki tüm müşteriler başarıyla çıkarıldı."));
    }

    /// <summary>
    /// Müşterinin tüm segment ilişkilerini kaldırır.
    /// </summary>
    [HttpPost("clear-customer/{customerId:guid}")]
    public async Task<IActionResult> RemoveAllSegmentsFromCustomerAsync(Guid customerId)
    {
        await _customerSegmentService.RemoveAllSegmentsFromCustomerAsync(customerId);
        return Ok(ApiResponse<object>.NoContent("Müşterinin tüm segment ilişkileri başarıyla kaldırıldı."));
    }
}
