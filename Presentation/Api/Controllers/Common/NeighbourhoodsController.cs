using Application.DTOs.Neighbourhood;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NeighbourhoodsController : ControllerBase
{
    private readonly INeighbourhoodService _service;

    public NeighbourhoodsController(INeighbourhoodService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<NeighbourhoodResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<NeighbourhoodResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<NeighbourhoodResponse>>> GetById(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<NeighbourhoodResponse>.Success(data));
    }

    [HttpGet("by-district/{districtId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NeighbourhoodResponse>>>> GetByDistrictId(Guid districtId)
    {
        var data = await _service.GetByDistrictIdAsync(districtId);
        return Ok(ApiResponse<List<NeighbourhoodResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<NeighbourhoodResponse>>> Create([FromBody] CreateNeighbourhoodRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<NeighbourhoodResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateNeighbourhoodRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Mahalle başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Mahalle başarıyla silindi."));
    }

    /// <summary>
    /// TSV dosyasından toplu mahalle aktarımı yapar.
    /// Dosya formatı: il{tab}ilce{tab}mahalle (başlık satırı opsiyonel).
    /// Eksik ilçeleri raporlar, mevcut mahalleleri atlar.
    /// </summary>
    [HttpPost("import")]
    public async Task<ActionResult<ApiResponse<NeighbourhoodImportResult>>> Import(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return Ok(ApiResponse<NeighbourhoodImportResult>.Fail("Dosya boş veya gönderilmedi.", 400));

        using var stream = file.OpenReadStream();
        var result = await _service.ImportFromFileAsync(stream);

        return Ok(ApiResponse<NeighbourhoodImportResult>.Success(result));
    }
}
