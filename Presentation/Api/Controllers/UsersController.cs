using Api.DTOs.User;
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
    public IActionResult GetAll()
    {
        var users = _userService.GetAll()
            .Select(u => new UserResponse(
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

        return Ok(users);
    }

    /// <summary>
    /// Id'ye göre kullanıcı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public IActionResult GetById(Guid id)
    {
        var user = _userService.GetById(id);
        if (user is null)
            return NotFound();

        var response = new UserResponse(
            user.Id,
            user.Name,
            user.LastName,
            user.Email,
            user.Gender,
            user.LastLoginDate,
            user.IsBlocked,
            user.CreatedDate,
            user.UpdatedDate);

        return Ok(response);
    }

    /// <summary>
    /// Yeni kullanıcı oluşturur.
    /// </summary>
    [HttpPost]
    public IActionResult Create([FromBody] CreateUserRequest request)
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

        _userService.Create(user);

        var response = new UserResponse(
            user.Id,
            user.Name,
            user.LastName,
            user.Email,
            user.Gender,
            user.LastLoginDate,
            user.IsBlocked,
            user.CreatedDate,
            user.UpdatedDate);

        return CreatedAtAction(nameof(GetById), new { id = user.Id }, response);
    }

    /// <summary>
    /// Mevcut kullanıcıyı günceller.
    /// </summary>
    [HttpPut("{id:guid}")]
    public IActionResult Update(Guid id, [FromBody] UpdateUserRequest request)
    {
        var user = _userService.GetById(id);
        if (user is null)
            return NotFound();

        user.Name = request.Name;
        user.LastName = request.LastName;
        user.Email = request.Email;
        user.Gender = request.Gender;
        user.IsBlocked = request.IsBlocked;

        _userService.Update(user);

        return NoContent();
    }

    /// <summary>
    /// Kullanıcıyı siler.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public IActionResult Delete(Guid id)
    {
        var user = _userService.GetById(id);
        if (user is null)
            return NotFound();

        _userService.Delete(id);

        return NoContent();
    }
}
