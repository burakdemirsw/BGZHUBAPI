using Ai.Application.Services;
using Api.Common.Models;
using Api.Common;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Warehouse;
using Wms.Application.Services;
using Wms.Domain.Entities;

namespace Api.Controllers.Wms;

[WmsRecordAccessRequired(typeof(WmsWarehouse))]
[Route("api/wms/warehouses")]
[AiActionApp("RAFTAKİP (WMS)")]
public class WmsWarehousesController : WmsControllerBase
{
    private readonly IWmsWarehouseService _warehouseService;

    public WmsWarehousesController(IWmsWarehouseService warehouseService)
    {
        _warehouseService = warehouseService;
    }

    /// <summary>
    /// Şirketin depolarını sayfalayarak getirir (SearchTerm ile arama, SortBy/SortDescending ile sıralama).
    /// </summary>
    [AiAction("wms.list_warehouses", AiAppActionKind.Read, "Depolar (arama ve sıralamayla).", MenuUrl = MenuUrls.WmsWarehouses)]
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<WarehouseResponse>>>> GetPagedAsync([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _warehouseService.GetPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WarehouseResponse>>.Success(data, data.TotalCount));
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
        var data = await _warehouseService.CreateAsync(request, RequiredUserId);
        var response = ApiResponse<WarehouseResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut depoyu günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateWarehouseRequest request)
    {
        await _warehouseService.UpdateAsync(id, request, RequiredUserId);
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
