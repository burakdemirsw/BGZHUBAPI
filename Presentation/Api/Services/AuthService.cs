using System.Security.Cryptography;
using System.Text;
using Application.Repositories;
using Application.Services;
using Domain.Entities;

namespace Api.Services;

/// <summary>
/// Register, Login ve RefreshToken işlemlerini yürüten servis.
/// </summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly ITokenService _tokenService;
    private readonly IConfiguration _configuration;

    public AuthService(
        IUserRepository userRepository,
        ITokenService tokenService,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _tokenService = tokenService;
        _configuration = configuration;
    }

    /// <summary>
    /// E-posta ve şifre ile giriş yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<Token> LoginAsync(string email, string password)
    {
        var user = await _userRepository.GetSingleAsync(u => u.Email == email, tracking: true);
        if (user is null)
            throw new InvalidOperationException("E-posta veya şifre hatalı.");

        var hashedPassword = HashPassword(password);
        if (user.PasswordHashed != hashedPassword)
            throw new InvalidOperationException("E-posta veya şifre hatalı.");

        if (user.IsBlocked)
            throw new InvalidOperationException("Kullanıcı hesabı engellenmiştir.");

        var token = await _tokenService.CreateAccessTokenAsync(user);
        await UpdateRefreshTokenAsync(user, token);

        user.LastLoginDate = DateTime.UtcNow;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        return token;
    }

    /// <summary>
    /// Yeni kullanıcı kaydı yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<Token> RegisterAsync(User user, string password)
    {
        var existingUser = await _userRepository.GetSingleAsync(u => u.Email == user.Email, tracking: false);
        if (existingUser is not null)
            throw new InvalidOperationException("Bu e-posta adresine ait kullanıcı bulunmaktadır.");

        user.Id = Guid.NewGuid();
        user.PasswordHashed = HashPassword(password);
        user.Password = string.Empty;
        user.CreatedDate = DateTime.UtcNow;
        user.UpdatedDate = DateTime.UtcNow;
        user.LastLoginDate = DateTime.UtcNow;
        user.IsBlocked = false;

        var token = await _tokenService.CreateAccessTokenAsync(user);
        user.RefreshToken = token.RefreshToken;

        var refreshMinutes = int.Parse(_configuration["Token:RefreshTokenExpirationMinutes"]!);
        user.RefreshTokenEndDate = token.Expiration.AddMinutes(refreshMinutes);

        await _userRepository.AddAsync(user);
        await _userRepository.SaveChangesAsync();

        return token;
    }

    /// <summary>
    /// RefreshToken ile yeni AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<Token> RefreshTokenLoginAsync(string refreshToken)
    {
        var user = await _userRepository.GetSingleAsync(u => u.RefreshToken == refreshToken, tracking: true);
        if (user is null || user.RefreshTokenEndDate <= DateTime.UtcNow)
            throw new InvalidOperationException("Geçersiz veya süresi dolmuş refresh token.");

        var token = await _tokenService.CreateAccessTokenAsync(user);
        await UpdateRefreshTokenAsync(user, token);

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        return token;
    }

    private async Task UpdateRefreshTokenAsync(User user, Token token)
    {
        user.RefreshToken = token.RefreshToken;

        var refreshMinutes = int.Parse(_configuration["Token:RefreshTokenExpirationMinutes"]!);
        user.RefreshTokenEndDate = token.Expiration.AddMinutes(refreshMinutes);
    }

    private string HashPassword(string password)
    {
        var key = _configuration["Token:SecurityKey"]!;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));

        return Convert.ToBase64String(hash);
    }
}
