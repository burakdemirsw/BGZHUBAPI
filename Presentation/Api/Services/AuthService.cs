using System.Security.Cryptography;
using System.Text;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Api.Services;

/// <summary>
/// Register, Login ve RefreshToken işlemlerini yürüten servis.
/// </summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IRoleUserRepository _roleUserRepository;
    private readonly ICompanyRepository _companyRepository;
    private readonly ITokenService _tokenService;
    private readonly IMailSettingService _mailSettingService;
    private readonly IConfiguration _configuration;

    public AuthService(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        IRoleUserRepository roleUserRepository,
        ICompanyRepository companyRepository,
        ITokenService tokenService,
        IMailSettingService mailSettingService,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _roleUserRepository = roleUserRepository;
        _companyRepository = companyRepository;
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
    /// Otomatik olarak "Customer" rolü ve yeni bir şirket atanır.
    /// UserTypeCode olarak "M" (Manager) atanır.
    /// </summary>
    public async Task<(Token token, User user)> RegisterAsync(User user, string password)
    {
        var existingUser = await _userRepository.GetSingleAsync(u => u.Email == user.Email, tracking: false);
        if (existingUser is not null)
            throw AppErrors.EmailAlreadyExists;

        // Kullanıcı için otomatik şirket oluştur
        var company = await CreateCompanyForUserAsync(user);

        user.Id = Guid.NewGuid();
        user.CompanyId = company.Id;
        user.UserTypeCode = "M"; // Manager olarak ata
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

        // Customer rolünü otomatik ata
        await AssignCustomerRoleAsync(user.Id);

        await SendWelcomeMailAsync(user);

        return (token, user);
    }

    /// <summary>
    /// Kullanıcı için otomatik şirket oluşturur.
    /// </summary>
    private async Task<Company> CreateCompanyForUserAsync(User user)
    {
        var company = new Company
        {
            Id = Guid.NewGuid(),
            Name = $"{user.Name} {user.LastName}",
            Email = user.Email,
            TaxNumber = string.Empty,
            TaxOffice = string.Empty,
            TradeRegisterNo = string.Empty,
            MersisNo = string.Empty,
            Phone = string.Empty,
            Website = string.Empty,
            LogoUrl = string.Empty,
            Address = string.Empty,
            PostalCode = string.Empty,
            CountryId = null,
            CityId = null,
            DistrictId = null,
            IsBlocked = false,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        await _companyRepository.AddAsync(company);
        await _companyRepository.SaveChangesAsync();

        return company;
    }

    /// <summary>
    /// Kullanıcıya "Customer" rolünü atar.
    /// </summary>
    private async Task AssignCustomerRoleAsync(Guid userId)
    {
        var customerRole = await _roleRepository
            .GetWhere(r => r.RoleDescription.ToLower() == "customer", tracking: false)
            .FirstOrDefaultAsync();

        if (customerRole is null)
            return; // Customer rolü yoksa sessizce devam et

        var roleUser = new RoleUser
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = customerRole.Id,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        await _roleUserRepository.AddAsync(roleUser);
        await _roleUserRepository.SaveChangesAsync();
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
