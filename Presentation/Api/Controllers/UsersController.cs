using Api.DTOs.User;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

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
    /// Tüm kullanıcıları getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var users = await _userService.GetAllAsync();

        var data = users.Select(u => new UserResponse(
            u.Id,
            u.Name,
            u.LastName,
            u.Email,
            u.Gender,
            u.LastLoginDate,
            u.IsBlocked,
            u.CreatedDate,
            u.UpdatedDate))
            .ToList();

        return Ok(ApiResponse<List<UserResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre kullanıcı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var user = await _userService.GetByIdAsync(id);
        if (user is null)
            return NotFound(ApiResponse<UserResponse>.NotFound("Kullanıcı bulunamadı."));

        var data = new UserResponse(
            user.Id,
            user.Name,
            user.LastName,
            user.Email,
            user.Gender,
            user.LastLoginDate,
            user.IsBlocked,
            user.CreatedDate,
            user.UpdatedDate);

        return Ok(ApiResponse<UserResponse>.Success(data));
    }

    /// <summary>
    /// Yeni kullanıcı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateUserRequest request)
    {
        var user = new Domain.Entities.User
        {
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email,
            Password = request.Password,
            PasswordHashed = request.Password, // TODO: Hash the password
            Gender = request.Gender,
            LastLoginDate = DateTime.UtcNow,
            RefreshToken = string.Empty,
            RefreshTokenEndDate = DateTime.UtcNow,
            IsBlocked = false
        };

        await _userService.CreateAsync(user);

        var data = new UserResponse(
            user.Id,
            user.Name,
            user.LastName,
            user.Email,
            user.Gender,
            user.LastLoginDate,
            user.IsBlocked,
            user.CreatedDate,
            user.UpdatedDate);

        var response = ApiResponse<UserResponse>.Created(data);

        return CreatedAtAction(nameof(GetByIdAsync), new { id = user.Id }, response);
    }

    /// <summary>
    /// Mevcut kullanıcıyı günceller.
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateUserRequest request)
    {
        var user = await _userService.GetByIdAsync(id);
        if (user is null)
            return NotFound(ApiResponse<object>.NotFound("Kullanıcı bulunamadı."));

        user.Name = request.Name;
        user.LastName = request.LastName;
        user.Email = request.Email;
        user.Gender = request.Gender;
        user.IsBlocked = request.IsBlocked;

        await _userService.UpdateAsync(user);

        return Ok(ApiResponse<object>.NoContent("Kullanıcı başarıyla güncellendi."));
    }

    /// <summary>
    /// Kullanıcıyı siler.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        var user = await _userService.GetByIdAsync(id);
        if (user is null)
            return NotFound(ApiResponse<object>.NotFound("Kullanıcı bulunamadı."));

        await _userService.DeleteAsync(id);

        return Ok(ApiResponse<object>.NoContent("Kullanıcı başarıyla silindi."));
    }
}
