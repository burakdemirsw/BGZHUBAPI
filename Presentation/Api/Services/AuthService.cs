using System.Security.Cryptography;
using System.Text;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Api.Services;

/// <summary>
/// Register, Login ve RefreshToken işlemlerini yürüten servis.
/// </summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly ITokenService _tokenService;
    private readonly IMailSettingService _mailSettingService;
    private readonly IConfiguration _configuration;

    public AuthService(
        IUserRepository userRepository,
        ITokenService tokenService,
        IMailSettingService mailSettingService,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _tokenService = tokenService;
        _mailSettingService = mailSettingService;
        _configuration = configuration;
    }

    /// <summary>
    /// E-posta ve şifre ile giriş yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<(Token token, User user)> LoginAsync(string email, string password)
    {
        var user = await _userRepository.GetSingleAsync(u => u.Email == email, tracking: true);
        if (user is null)
            throw AppErrors.InvalidCredentials;

        var hashedPassword = HashPassword(password);
        if (user.PasswordHashed != hashedPassword)
            throw AppErrors.InvalidCredentials;

        if (user.IsBlocked)
            throw AppErrors.UserBlocked;

        var token = await _tokenService.CreateAccessTokenAsync(user);
        await UpdateRefreshTokenAsync(user, token);

        user.LastLoginDate = DateTime.UtcNow;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        return (token, user);
    }

    /// <summary>
    /// Yeni kullanıcı kaydı yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<(Token token, User user)> RegisterAsync(User user, string password)
    {
        var existingUser = await _userRepository.GetSingleAsync(u => u.Email == user.Email, tracking: false);
        if (existingUser is not null)
            throw AppErrors.EmailAlreadyExists;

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

        await SendWelcomeMailAsync(user);

        return (token, user);
    }

    /// <summary>
    /// RefreshToken ile yeni AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<(Token token, User user)> RefreshTokenLoginAsync(string refreshToken)
    {
        var user = await _userRepository.GetSingleAsync(u => u.RefreshToken == refreshToken, tracking: true);
        if (user is null || user.RefreshTokenEndDate <= DateTime.UtcNow)
            throw AppErrors.InvalidRefreshToken;

        var token = await _tokenService.CreateAccessTokenAsync(user);
        await UpdateRefreshTokenAsync(user, token);

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        return (token, user);
    }

    private async Task UpdateRefreshTokenAsync(User user, Token token)
    {
        user.RefreshToken = token.RefreshToken;

        var refreshMinutes = int.Parse(_configuration["Token:RefreshTokenExpirationMinutes"]!);
        user.RefreshTokenEndDate = token.Expiration.AddMinutes(refreshMinutes);
    }

    private async Task SendWelcomeMailAsync(User user)
    {
        try
        {
            var allSettings = await _mailSettingService.GetAllAsync();
            var defaultSetting = allSettings.FirstOrDefault(ms => ms.IsFirst && !ms.IsBlocked);
            if (defaultSetting is null)
                return;

            var body = $"""
                <h2>Hoş Geldiniz, {user.Name} {user.LastName}!</h2>
                <p>AI Message platformuna başarıyla kayıt oldunuz.</p>
                <p>E-posta: <strong>{user.Email}</strong></p>
                <br/>
                <p>Keyifli kullanımlar dileriz.</p>
                """;

            var request = new SendMailRequest(
                MailSettingId: defaultSetting.Id,
                To: user.Email,
                Subject: "AI Message - Hoş Geldiniz!",
                Body: body,
                IsHtml: true);

            await _mailSettingService.SendMailAsync(request);
        }
        catch
        {
            // Mail gönderimi başarısız olsa bile kayıt işlemi engellenmez
        }
    }

    private string HashPassword(string password)
    {
        var key = _configuration["Token:SecurityKey"]!;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));

        return Convert.ToBase64String(hash);
    }
}
