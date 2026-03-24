using System.Security.Cryptography;
using System.Text;
using Application.DTOs.MailSetting;
using Application.DTOs.RegisterInvitation;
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
    private readonly IRegisterInvitationRepository _registerInvitationRepository;
    private readonly ITokenService _tokenService;
    private readonly IMailSettingService _mailSettingService;
    private readonly IConfiguration _configuration;

    public AuthService(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        IRoleUserRepository roleUserRepository,
        ICompanyRepository companyRepository,
        IRegisterInvitationRepository registerInvitationRepository,
        ITokenService tokenService,
        IMailSettingService mailSettingService,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _roleUserRepository = roleUserRepository;
        _companyRepository = companyRepository;
        _registerInvitationRepository = registerInvitationRepository;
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

    /// <summary>
    /// Kayıt daveti oluşturur ve davet e-postası gönderir.
    /// E-posta sistemde zaten kayıtlıysa hata fırlatır.
    /// </summary>
    public async Task<RegisterInvitationResponse> SendRegisterMailToUserAsync(SendRegisterInvitationRequest request, Guid invitedByUserId)
    {
        ArgumentNullException.ThrowIfNull(request);

        // E-posta kontrolü
        var existingUser = await _userRepository.GetSingleAsync(u => u.Email == request.Email, tracking: false);
        if (existingUser is not null)
            throw AppErrors.RegisterInvitationEmailAlreadyExists;

        // Şirket kontrolü
        var company = await _companyRepository.GetByIdAsync(request.CompanyId);
        if (company is null)
            throw AppErrors.CompanyNotFound;

        var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;

        var invitation = new RegisterInvitation
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            InvitedByUserId = invitedByUserId,
            Email = request.Email,
            Token = token,
            IsUsed = false,
            UsedDate = null,
            ExpiredDate = now.AddDays(7),
            IsActive = true,
            CreatedDate = now,
            UpdatedDate = now
        };

        await _registerInvitationRepository.AddAsync(invitation);
        await _registerInvitationRepository.SaveChangesAsync();

        await SendInvitationMailAsync(invitation, request.Name, request.LastName);

        return new RegisterInvitationResponse(
            invitation.Id,
            invitation.CompanyId,
            invitation.InvitedByUserId,
            invitation.Email,
            invitation.Token,
            invitation.IsUsed,
            invitation.UsedDate,
            invitation.ExpiredDate,
            invitation.IsActive,
            invitation.CreatedDate);
    }

    /// <summary>
    /// Davet tokeni ile şirket altında yeni kullanıcı kaydı yapar.
    /// </summary>
    public async Task<(Token token, User user)> RegisterWithInvitationAsync(RegisterWithInvitationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Token kontrolü
        var invitation = await _registerInvitationRepository
            .GetSingleAsync(ri => ri.Token == request.Token, tracking: true);

        if (invitation is null)
            throw AppErrors.RegisterInvitationTokenInvalid;

        if (invitation.IsUsed)
            throw AppErrors.RegisterInvitationAlreadyUsed;

        if (invitation.ExpiredDate < DateTime.UtcNow)
            throw AppErrors.RegisterInvitationExpired;

        if (!invitation.IsActive)
            throw AppErrors.RegisterInvitationNotFound;

        // E-posta kontrolü
        var existingUser = await _userRepository.GetSingleAsync(u => u.Email == request.Email, tracking: false);
        if (existingUser is not null)
            throw AppErrors.RegisterInvitationEmailAlreadyExists;

        // Şirket kontrolü
        var company = await _companyRepository.GetByIdAsync(request.CompanyId);
        if (company is null)
            throw AppErrors.CompanyNotFound;

        var now = DateTime.UtcNow;

        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email,
            CompanyId = request.CompanyId,
            UserTypeCode = "U",
            PasswordHashed = HashPassword(request.Password),
            Password = string.Empty,
            CreatedDate = now,
            UpdatedDate = now,
            LastLoginDate = now,
            IsBlocked = false
        };

        var accessToken = await _tokenService.CreateAccessTokenAsync(user);
        user.RefreshToken = accessToken.RefreshToken;

        var refreshMinutes = int.Parse(_configuration["Token:RefreshTokenExpirationMinutes"]!);
        user.RefreshTokenEndDate = accessToken.Expiration.AddMinutes(refreshMinutes);

        await _userRepository.AddAsync(user);
        await _userRepository.SaveChangesAsync();

        // Customer rolünü ata
        await AssignCustomerRoleAsync(user.Id);

        // Daveti kullanıldı olarak işaretle
        invitation.IsUsed = true;
        invitation.UsedDate = now;
        invitation.UpdatedDate = now;
        _registerInvitationRepository.Update(invitation);
        await _registerInvitationRepository.SaveChangesAsync();

        return (accessToken, user);
    }

    /// <summary>
    /// Davet e-postası gönderir.
    /// </summary>
    private async Task SendInvitationMailAsync(RegisterInvitation invitation, string name, string lastName)
    {
        try
        {
            var allSettings = await _mailSettingService.GetAllAsync();
            var defaultSetting = allSettings.FirstOrDefault(ms => ms.IsFirst && !ms.IsBlocked);
            if (defaultSetting is null)
                return;

            var body = $"""
                <h2>Merhaba {name} {lastName},</h2>
                <p>AI Message platformuna davet edildiniz.</p>
                <p>Kayıt olmak için aşağıdaki davet kodunu kullanabilirsiniz:</p>
                <p><strong>{invitation.Token}</strong></p>
                <p>Bu davet {invitation.ExpiredDate:dd.MM.yyyy HH:mm} tarihine kadar geçerlidir.</p>
                <br/>
                <p>İyi günler dileriz.</p>
                """;

            var mailRequest = new SendMailRequest(
                MailSettingId: defaultSetting.Id,
                To: invitation.Email,
                Subject: "AI Message - Kayıt Daveti",
                Body: body,
                IsHtml: true);

            await _mailSettingService.SendMailAsync(mailRequest);
        }
        catch
        {
            // Mail gönderimi başarısız olsa bile davet oluşturma engellenmez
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
