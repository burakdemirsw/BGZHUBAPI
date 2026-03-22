using Application.DTOs.User;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>
    /// Tüm kullanıcıları sayfalı getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PaginatedResponse<UserResponse>>>> GetAllAsync([FromQuery] PaginatedRequest request)
    {
        var (items, totalCount) = await _userService.GetAllAsync(request.Page, request.PageSize);
        var data = PaginatedResponse<UserResponse>.Create(items, totalCount, request.Page, request.PageSize);
        return Ok(ApiResponse<PaginatedResponse<UserResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre kullanıcı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _userService.GetByIdAsync(id);
        return Ok(ApiResponse<UserResponse>.Success(data));
    }

    /// <summary>
    /// Yeni kullanıcı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserResponse>>> CreateAsync([FromBody] CreateUserRequest request)
    {
        var data = await _userService.CreateAsync(request);
        var response = ApiResponse<UserResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut kullanıcıyı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateUserRequest request)
    {
        await _userService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kullanıcı başarıyla güncellendi."));
    }

    /// <summary>
    /// Kullanıcıyı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _userService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Kullanıcı başarıyla silindi."));
    }
}
