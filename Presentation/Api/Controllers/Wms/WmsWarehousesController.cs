using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Warehouse;
using Wms.Application.Services;

namespace Api.Controllers.Wms;

[Route("api/wms/warehouses")]
public class WmsWarehousesController : WmsControllerBase
{
    private readonly IWmsWarehouseService _warehouseService;

    public WmsWarehousesController(IWmsWarehouseService warehouseService)
    {
        _warehouseService = warehouseService;
    }

    /// <summary>
    /// Şirketin depolarını getirir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<WarehouseResponse>>>> GetByCompanyIdAsync(Guid companyId)
    {
        var data = await _warehouseService.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<WarehouseResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Id'ye göre depo getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<WarehouseResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _warehouseService.GetByIdAsync(id);
        return Ok(ApiResponse<WarehouseResponse>.Success(data));
    }

    /// <summary>
    /// Depo koduna göre depo getirir.
    /// </summary>
    [HttpGet("by-code/{companyId:guid}/{warehouseCode}")]
    public async Task<ActionResult<ApiResponse<WarehouseResponse>>> GetByCodeAsync(Guid companyId, string warehouseCode)
    {
        var data = await _warehouseService.GetByCodeAsync(companyId, warehouseCode);
        return Ok(ApiResponse<WarehouseResponse>.Success(data));
    }

    /// <summary>
    /// Yeni depo oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<WarehouseResponse>>> CreateAsync([FromBody] CreateWarehouseRequest request)
    {
        var data = await _warehouseService.CreateAsync(request, CurrentUserId);
        var response = ApiResponse<WarehouseResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut depoyu günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateWarehouseRequest request)
    {
        await _warehouseService.UpdateAsync(id, request, CurrentUserId);
        return Ok(ApiResponse<object>.NoContent("Depo başarıyla güncellendi."));
    }

    /// <summary>
    /// Depoyu siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _warehouseService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Depo başarıyla silindi."));
    }
}
