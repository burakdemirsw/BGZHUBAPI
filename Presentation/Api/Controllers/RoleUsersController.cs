using Application.DTOs.RoleUser;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class RoleUsersController : ControllerBase
{
    private readonly IRoleUserService _roleUserService;

    public RoleUsersController(IRoleUserService roleUserService)
    {
        _roleUserService = roleUserService;
    }

    /// <summary>
    /// Tüm rol-kullanıcı ilişkilerini getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _roleUserService.GetAllAsync();
        return Ok(ApiResponse<List<RoleUserResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre rol-kullanıcı ilişkisi getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _roleUserService.GetByIdAsync(id);
        return Ok(ApiResponse<RoleUserResponse>.Success(data));
    }

    /// <summary>
    /// Belirli bir role ait tüm kullanıcı ilişkilerini getirir.
    /// </summary>
    [HttpGet("by-role/{roleId:guid}")]
    public async Task<IActionResult> GetByRoleIdAsync(Guid roleId)
    {
        var data = await _roleUserService.GetByRoleIdAsync(roleId);
        return Ok(ApiResponse<List<RoleUserResponse>>.Success(data));
    }

    /// <summary>
    /// Belirli bir kullanıcıya ait tüm rol ilişkilerini getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _roleUserService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<RoleUserResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni rol-kullanıcı ilişkisi oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateRoleUserRequest request)
    {
        var data = await _roleUserService.CreateAsync(request);
        var response = ApiResponse<RoleUserResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Toplu rol-kullanıcı ilişkisi oluşturur.
    /// </summary>
    [HttpPost("bulk")]
    public async Task<IActionResult> CreateBulkAsync([FromBody] CreateBulkRoleUserRequest request)
    {
        var data = await _roleUserService.CreateBulkAsync(request);

        if (data.FailedCount > 0 && data.SuccessCount == 0)
        {
            return BadRequest(ApiResponse<BulkRoleUserResponse>.Fail("Tüm işlemler başarısız oldu.", 400));
        }

        if (data.FailedCount > 0)
        {
            return Ok(ApiResponse<BulkRoleUserResponse>.Success(data, 
                $"{data.SuccessCount} kayıt başarılı, {data.FailedCount} kayıt başarısız oldu."));
        }

        return Ok(ApiResponse<BulkRoleUserResponse>.Created(data, 
            $"{data.SuccessCount} rol-kullanıcı ilişkisi başarıyla oluşturuldu."));
    }

    /// <summary>
    /// Mevcut rol-kullanıcı ilişkisini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateRoleUserRequest request)
    {
        await _roleUserService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Rol-Kullanıcı ilişkisi başarıyla güncellendi."));
    }

    /// <summary>
    /// Rol-kullanıcı ilişkisini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _roleUserService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Rol-Kullanıcı ilişkisi başarıyla silindi."));
    }
}
