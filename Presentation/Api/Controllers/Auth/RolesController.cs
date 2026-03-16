using Application.DTOs.Role;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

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
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _roleService.GetAllAsync();
        return Ok(ApiResponse<List<RoleResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre rol getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _roleService.GetByIdAsync(id);
        return Ok(ApiResponse<RoleResponse>.Success(data));
    }

    /// <summary>
    /// Yeni rol oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateRoleRequest request)
    {
        var data = await _roleService.CreateAsync(request);
        var response = ApiResponse<RoleResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut rolü günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateRoleRequest request)
    {
        await _roleService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Rol başarıyla güncellendi."));
    }

    /// <summary>
    /// Rolü siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _roleService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Rol başarıyla silindi."));
    }
}
