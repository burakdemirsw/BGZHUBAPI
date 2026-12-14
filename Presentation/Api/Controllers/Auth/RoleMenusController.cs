using Application.DTOs.RoleMenu;
using Api.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Rollerin menüleri bütün şirketlerde ortaktır: değiştiren uçlar yalnız Sistem Yöneticisi'ne, okuma oturumlu herkese açıktır.</summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class RoleMenusController : ControllerBase
{
    private readonly IRoleMenuService _roleMenuService;

    public RoleMenusController(IRoleMenuService roleMenuService)
    {
        _roleMenuService = roleMenuService;
    }

    /// <summary>
    /// Tüm rol-menü ilişkilerini getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<RoleMenuResponse>>>> GetAllAsync()
    {
        var data = await _roleMenuService.GetAllAsync();
        return Ok(ApiResponse<List<RoleMenuResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre rol-menü ilişkisi getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<RoleMenuResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _roleMenuService.GetByIdAsync(id);
        return Ok(ApiResponse<RoleMenuResponse>.Success(data));
    }

    /// <summary>
    /// Belirli bir role ait tüm menü yetkilerini getirir.
    /// </summary>
    [HttpGet("by-role/{roleId:guid}")]
    public async Task<ActionResult<ApiResponse<List<RoleMenuResponse>>>> GetByRoleIdAsync(Guid roleId)
    {
        var data = await _roleMenuService.GetByRoleIdAsync(roleId);
        return Ok(ApiResponse<List<RoleMenuResponse>>.Success(data));
    }

    /// <summary>
    /// Belirli bir kullanıcının tüm rollerine ait menüleri getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserMenuResponse>>>> GetMenusByUserIdAsync(Guid userId)
    {
        var data = await _roleMenuService.GetMenusByUserIdAsync(userId);
        return Ok(ApiResponse<List<UserMenuResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcının belirli bir URL'ye erişim yetkisi olup olmadığını kontrol eder.
    /// </summary>
    [HttpGet("is-authorized/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> IsUserAuthorizedMenuAsync(Guid userId, [FromQuery] string url)
    {
        var isAuthorized = await _roleMenuService.IsUserAuthorizedMenuAsync(userId, url);
        return Ok(ApiResponse<bool>.Success(isAuthorized));
    }

    /// <summary>
    /// Yeni rol-menü ilişkisi oluşturur.
    /// </summary>
    [HttpPost]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<RoleMenuResponse>>> CreateAsync([FromBody] CreateRoleMenuRequest request)
    {
        var data = await _roleMenuService.CreateAsync(request);
        var response = ApiResponse<RoleMenuResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut rol-menü ilişkisini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateRoleMenuRequest request)
    {
        await _roleMenuService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Rol-Menü ilişkisi başarıyla güncellendi."));
    }

    /// <summary>
    /// Rol-menü ilişkisini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _roleMenuService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Rol-Menü ilişkisi başarıyla silindi."));
    }
}
