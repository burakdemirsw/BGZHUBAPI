using Application.DTOs.Item;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ItemsController : ControllerBase
{
    private readonly IItemService _itemService;

    public ItemsController(IItemService itemService)
    {
        _itemService = itemService;
    }

    /// <summary>
    /// Tüm ürünleri getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _itemService.GetAllAsync();
        return Ok(ApiResponse<List<ItemResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre ürün getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _itemService.GetByIdAsync(id);
        return Ok(ApiResponse<ItemResponse>.Success(data));
    }

    /// <summary>
    /// Uygulamaya ait ürünleri getirir.
    /// </summary>
    [HttpGet("by-application/{applicationId:guid}")]
    public async Task<IActionResult> GetByApplicationIdAsync(Guid applicationId)
    {
        var data = await _itemService.GetByApplicationIdAsync(applicationId);
        return Ok(ApiResponse<List<ItemResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni ürün oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateItemRequest request)
    {
        var data = await _itemService.CreateAsync(request);
        var response = ApiResponse<ItemResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut ürünü günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateItemRequest request)
    {
        await _itemService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Ürün başarıyla güncellendi."));
    }

    /// <summary>
    /// Ürünü siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _itemService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Ürün başarıyla silindi."));
    }
}
