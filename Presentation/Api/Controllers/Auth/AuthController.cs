using Api.DTOs.Auth;
using Api.Common.Models;
using Application.Services;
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
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> LoginAsync([FromBody] LoginRequest request)
    {
        var (token, user) = await _authService.LoginAsync(request.Email, request.Password);

        var data = new AuthResponse(
            user.Id,
            user.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate);

        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    /// <summary>
    /// Yeni kullanıcı kaydı yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RegisterAsync([FromBody] RegisterRequest request)
    {
        var user = new Domain.Entities.User
        {
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email
        };

        var (token, registeredUser) = await _authService.RegisterAsync(user, request.Password);

        var data = new AuthResponse(
            user.Id,
            registeredUser.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            registeredUser.Name,
            registeredUser.LastName,
            registeredUser.LastLoginDate);

        return Ok(ApiResponse<AuthResponse>.Created(data));
    }

    /// <summary>
    /// RefreshToken ile yeni AccessToken ve RefreshToken alır.
    /// </summary>
    [HttpPost("refresh-token")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RefreshTokenAsync([FromBody] RefreshTokenRequest request)
    {
        var (token, user) = await _authService.RefreshTokenLoginAsync(request.RefreshToken);

        var data = new AuthResponse(
            user.Id,
            user.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate);

        return Ok(ApiResponse<AuthResponse>.Success(data));
    }
}
