using Application.DTOs.RoleUser;
using Api.Common.Models;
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
    public async Task<ActionResult<ApiResponse<List<RoleUserResponse>>>> GetAllAsync()
    {
        var data = await _roleUserService.GetAllAsync();
        return Ok(ApiResponse<List<RoleUserResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre rol-kullanıcı ilişkisi getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<RoleUserResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _roleUserService.GetByIdAsync(id);
        return Ok(ApiResponse<RoleUserResponse>.Success(data));
    }

    /// <summary>
    /// Belirli bir role ait tüm kullanıcı ilişkilerini getirir.
    /// </summary>
    [HttpGet("by-role/{roleId:guid}")]
    public async Task<ActionResult<ApiResponse<List<RoleUserResponse>>>> GetByRoleIdAsync(Guid roleId)
    {
        var data = await _roleUserService.GetByRoleIdAsync(roleId);
        return Ok(ApiResponse<List<RoleUserResponse>>.Success(data));
    }

    /// <summary>
    /// Belirli bir kullanıcıya ait tüm rol ilişkilerini getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<RoleUserResponse>>>> GetByUserIdAsync(Guid userId)
    {
        var data = await _roleUserService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<RoleUserResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni rol-kullanıcı ilişkisi oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<RoleUserResponse>>> CreateAsync([FromBody] CreateRoleUserRequest request)
    {
        var data = await _roleUserService.CreateAsync(request);
        var response = ApiResponse<RoleUserResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Toplu rol-kullanıcı ilişkisi oluşturur.
    /// </summary>
    [HttpPost("bulk")]
    public async Task<ActionResult<ApiResponse<BulkRoleUserResponse>>> CreateBulkAsync([FromBody] CreateBulkRoleUserRequest request)
    {
        var data = await _roleUserService.CreateBulkAsync(request);

        if (data.FailedCount > 0 && data.SuccessCount == 0)
        {
            return BadRequest(ApiResponse<BulkRoleUserResponse>.Fail("Tüm işlemler başarısız oldu.", 400));
        }

        return Ok(ApiResponse<BulkRoleUserResponse>.Success(data));
    }

    /// <summary>
    /// Mevcut rol-kullanıcı ilişkisini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateRoleUserRequest request)
    {
        await _roleUserService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent(""));
    }

    /// <summary>
    /// Rol-kullanıcı ilişkisini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _roleUserService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent(""));
    }
}
