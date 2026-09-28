using Api.Common.Models;
using Application.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Kullanıcı girişi yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> LoginAsync([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(ApiResponse<AuthResponse>.Fail("Email ve şifre zorunludur.", 400));

        var (token, user, _) = await _authService.LoginAsync(request.Email, request.Password, request.ApplicationCode);

        var data = MapAuthResponse(user, token, token.RefreshToken);
        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    /// <summary>
    /// Yeni kullanıcı kaydı yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RegisterAsync([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(ApiResponse<AuthResponse>.Fail("Email ve şifre zorunludur.", 400));

        var user = new User
        {
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email.Trim(),
            Gender = request.Gender,
            CompanyId = request.CompanyId
        };

        var (token, registeredUser) = await _authService.RegisterAsync(user, request.Password, request.ApplicationCode);

        var data = MapAuthResponse(registeredUser, token, token.RefreshToken);
        return Ok(ApiResponse<AuthResponse>.Created(data));
    }

    /// <summary>
    /// RefreshToken ile yeni AccessToken ve RefreshToken alır.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("refresh-token")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RefreshTokenAsync([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return BadRequest(ApiResponse<AuthResponse>.Fail("RefreshToken zorunludur.", 400));

        var (token, user, _) = await _authService.RefreshTokenLoginAsync(request.RefreshToken);

        var data = MapAuthResponse(user, token, token.RefreshToken);
        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    private static AuthResponse MapAuthResponse(User user, Token token, string refreshToken)
    {
        return new AuthResponse(
            user.Id,
            user.CompanyId,
            token.AccessToken,
            refreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate);
    }
}

public record LoginRequest(string Email, string Password, string? ApplicationCode = null);

public record RegisterRequest(
    string Name,
    string LastName,
    string Email,
    string Password,
    string? Gender  = "Company",
    Guid? CompanyId = null,
    string? ApplicationCode = null);

public record RefreshTokenRequest(string RefreshToken);

public record AuthResponse(
    Guid UserId,
    Guid? CompanyId,
    string AccessToken,
    string RefreshToken,
    DateTime Expiration,
    string Name,
    string LastName,
    DateTime LastLoginDate);
