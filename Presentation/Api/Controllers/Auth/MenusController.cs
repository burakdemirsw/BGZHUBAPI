using Application.DTOs.Menu;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class MenusController : ControllerBase
{
    private readonly IMenuService _menuService;

    public MenusController(IMenuService menuService)
    {
        _menuService = menuService;
    }

    /// <summary>
    /// Tüm menüleri getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<MenuResponse>>>> GetAllAsync()
    {
        var data = await _menuService.GetAllAsync();
        return Ok(ApiResponse<List<MenuResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre menü getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<MenuResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _menuService.GetByIdAsync(id);
        return Ok(ApiResponse<MenuResponse>.Success(data));
    }

    /// <summary>
    /// Yeni menü oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<MenuResponse>>> CreateAsync([FromBody] CreateMenuRequest request)
    {
        var data = await _menuService.CreateAsync(request);
        var response = ApiResponse<MenuResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut menüyü günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateMenuRequest request)
    {
        await _menuService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Menü başarıyla güncellendi."));
    }

    /// <summary>
    /// Menüyü siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _menuService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Menü başarıyla silindi."));
    }
}
