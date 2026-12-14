using System.Security.Claims;
using Application.DTOs.Menu;
using Application.DTOs.RoleUser;
using Api.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Menüler bütün şirketlerde ortaktır: değiştiren uçlar yalnız Sistem Yöneticisi'ne, okuma oturumlu herkese açıktır.</summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class MenusController : ControllerBase
{
    private readonly IMenuService _menuService;
    private readonly IRoleUserService _roleUserService;

    public MenusController(IMenuService menuService, IRoleUserService roleUserService)
    {
        _menuService = menuService;
        _roleUserService = roleUserService;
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
    [SystemAdminRequired]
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
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateMenuRequest request)
    {
        await _menuService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Menü başarıyla güncellendi."));
    }

    /// <summary>
    /// Menüyü siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _menuService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Menü başarıyla silindi."));
    }

    /// <summary>
    /// Oturumdaki kullanıcının yan menüyü düzenleyip düzenleyemeyeceğini döner; yan menü düzenle düğmesini buna göre gösterir.
    /// </summary>
    [HttpPost("access")]
    public async Task<ActionResult<ApiResponse<MenuAccessResponse>>> GetAccessAsync(CancellationToken cancellationToken)
    {
        bool canManage = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            && await _roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
        return Ok(ApiResponse<MenuAccessResponse>.Success(new MenuAccessResponse(canManage)));
    }

    /// <summary>
    /// Yan menünün düzenleme modundaki ad, sıra ve başlık değişikliklerini tek seferde kaydeder (yalnız Sistem Yöneticisi).
    /// </summary>
    [HttpPost("arrange")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> ArrangeAsync([FromBody] ArrangeMenusRequest request)
    {
        await _menuService.ArrangeAsync(request);
        return Ok(ApiResponse<object>.NoContent("Menü düzeni kaydedildi."));
    }
}
