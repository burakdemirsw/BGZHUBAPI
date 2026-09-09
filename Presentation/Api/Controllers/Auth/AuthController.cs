using Api.Common.Models;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUserRepository _userRepository;
    private readonly ITokenService _tokenService;
    private readonly IPasswordHasher<User> _passwordHasher;

    public AuthController(IUserRepository userRepository, ITokenService tokenService)
    {
        _userRepository = userRepository;
        _tokenService = tokenService;
        _passwordHasher = new PasswordHasher<User>();
    }

    /// <summary>
    /// Kullanıcı giriş işlemi yapar ve JWT token üretir.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> LoginAsync([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(ApiResponse<AuthResponse>.Fail("Email ve şifre zorunludur.", 400));

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _userRepository.GetSingleAsync(u => u.Email.ToLower() == normalizedEmail);

        if (user is null)
            return Unauthorized(ApiResponse<AuthResponse>.Fail("Geçersiz email veya şifre.", 401));

        if (user.IsBlocked)
            return Unauthorized(ApiResponse<AuthResponse>.Fail("Kullanıcı hesabı engellenmiş.", 401));

        var passwordMatched = user.Password == request.Password || user.PasswordHashed == request.Password;

        if (!passwordMatched && !string.IsNullOrWhiteSpace(user.PasswordHashed))
        {
            var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHashed, request.Password);
            passwordMatched = verifyResult != PasswordVerificationResult.Failed;
        }

        if (!passwordMatched)
            return Unauthorized(ApiResponse<AuthResponse>.Fail("Geçersiz email veya şifre.", 401));

        var token = await _tokenService.CreateAccessTokenAsync(user);
        var refreshToken = await _tokenService.CreateRefreshTokenAsync();

        user.RefreshToken = refreshToken;
        user.RefreshTokenEndDate = DateTime.Now.AddDays(14);
        user.LastLoginDate = DateTime.Now;
        user.UpdatedDate = DateTime.Now;

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        var data = new AuthResponse(
            UserId: user.Id,
            Name: user.Name,
            LastName: user.LastName,
            Email: user.Email,
            AccessToken: token.AccessToken,
            RefreshToken: refreshToken,
            Expiration: token.Expiration);

        return Ok(ApiResponse<AuthResponse>.Success(data));
    }
}

public record LoginRequest(string Email, string Password);

public record AuthResponse(
    Guid UserId,
    string Name,
    string LastName,
    string Email,
    string AccessToken,
    string RefreshToken,
    DateTime Expiration);
