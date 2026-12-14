using Application.DTOs.Role;
using Api.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Roller bütün şirketlerde ortaktır: değiştiren uçlar yalnız Sistem Yöneticisi'ne, okuma oturumlu herkese açıktır.</summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class RolesController : ControllerBase
{
    private readonly IRoleService _roleService;

    public RolesController(IRoleService roleService)
    {
        _roleService = roleService;
    }

    /// <summary>
    /// Tüm rolleri getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<RoleResponse>>>> GetAllAsync()
    {
        var data = await _roleService.GetAllAsync();
        return Ok(ApiResponse<List<RoleResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre rol getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<RoleResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _roleService.GetByIdAsync(id);
        return Ok(ApiResponse<RoleResponse>.Success(data));
    }

    /// <summary>
    /// Yeni rol oluşturur.
    /// </summary>
    [HttpPost]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<RoleResponse>>> CreateAsync([FromBody] CreateRoleRequest request)
    {
        var data = await _roleService.CreateAsync(request);
        var response = ApiResponse<RoleResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut rolü günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateRoleRequest request)
    {
        await _roleService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Rol başarıyla güncellendi."));
    }

    /// <summary>
    /// Rolü siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _roleService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Rol başarıyla silindi."));
    }
}
