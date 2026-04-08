using System.Security.Cryptography;
using System.Text;
using Application.DTOs.MailSetting;
using Application.DTOs.RegisterInvitation;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Domain.Entities;
using Domain.Enums;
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
    private readonly ICompanySettingRepository _companySettingRepository;
    private readonly IRegisterInvitationRepository _registerInvitationRepository;
    private readonly ISegmentRepository _segmentRepository;
    private readonly ITagRepository _tagRepository;
    private readonly IShortcutTypeRepository _shortcutTypeRepository;
    private readonly IShortcutRepository _shortcutRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly ITeamUserRepository _teamUserRepository;
    private readonly ITokenService _tokenService;
    private readonly IMailSettingService _mailSettingService;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly IPlanValidationService _planValidationService;
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IAiAssistantRepository _aiAssistantRepository;
    private readonly IAiProviderRepository _aiProviderRepository;
    private readonly IAiModelRepository _aiModelRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly ICustomerDescriptionRepository _customerDescriptionRepository;
    private readonly ISocialMediaAccountRepository _socialMediaAccountRepository;
    private readonly IConfiguration _configuration;

    public AuthService(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        IRoleUserRepository roleUserRepository,
        ICompanyRepository companyRepository,
        ICompanySettingRepository companySettingRepository,
        IRegisterInvitationRepository registerInvitationRepository,
        ISegmentRepository segmentRepository,
        ITagRepository tagRepository,
        IShortcutTypeRepository shortcutTypeRepository,
        IShortcutRepository shortcutRepository,
        ITeamRepository teamRepository,
        ITeamUserRepository teamUserRepository,
        ITokenService tokenService,
        IMailSettingService mailSettingService,
        IEmailTemplateService emailTemplateService,
        IPlanValidationService planValidationService,
        ISubscriptionRepository subscriptionRepository,
        IAiAssistantRepository aiAssistantRepository,
        IAiProviderRepository aiProviderRepository,
        IAiModelRepository aiModelRepository,
        ICustomerRepository customerRepository,
        ICustomerDescriptionRepository customerDescriptionRepository,
        ISocialMediaAccountRepository socialMediaAccountRepository,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _roleUserRepository = roleUserRepository;
        _companyRepository = companyRepository;
        _companySettingRepository = companySettingRepository;
        _registerInvitationRepository = registerInvitationRepository;
        _segmentRepository = segmentRepository;
        _tagRepository = tagRepository;
        _shortcutTypeRepository = shortcutTypeRepository;
        _shortcutRepository = shortcutRepository;
        _teamRepository = teamRepository;
        _teamUserRepository = teamUserRepository;
        _tokenService = tokenService;
        _mailSettingService = mailSettingService;
        _emailTemplateService = emailTemplateService;
        _planValidationService = planValidationService;
        _subscriptionRepository = subscriptionRepository;
        _aiAssistantRepository = aiAssistantRepository;
        _aiProviderRepository = aiProviderRepository;
        _aiModelRepository = aiModelRepository;
        _customerRepository = customerRepository;
        _customerDescriptionRepository = customerDescriptionRepository;
        _socialMediaAccountRepository = socialMediaAccountRepository;
        _configuration = configuration;
    }

    /// <summary>
    /// E-posta ve şifre ile giriş yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<(Token token, User user, Subscription? subscription)> LoginAsync(string email, string password)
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

        user.LastLoginDate = DateTime.Now;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        var subscription = await GetActiveSubscriptionOrDefaultAsync(user.CompanyId);

        return (token, user, subscription);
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
        user.CreatedDate = DateTime.Now;
        user.UpdatedDate = DateTime.Now;
        user.LastLoginDate = DateTime.Now;
        user.IsBlocked = false;
        user.IsMailConfirmed = false;
        var token = await _tokenService.CreateAccessTokenAsync(user);
        user.RefreshToken = token.RefreshToken;

        var refreshMinutes = int.Parse(_configuration["Token:RefreshTokenExpirationMinutes"]!);
        user.RefreshTokenEndDate = token.Expiration.AddMinutes(refreshMinutes);

        await _userRepository.AddAsync(user);
        await _userRepository.SaveChangesAsync();

        // Yeni şirket için tüm varsayılan verileri oluştur
        await InitializeNewCompanyAsync(company.Id, user.Id);

        await SendWelcomeMailAsync(user);

        return (token, user);
    }

    /// <summary>
    /// Belirtilen şirket altında yeni kullanıcı kaydı yapar.
    /// Eğer companyId null ise, otomatik olarak yeni bir şirket oluşturur.
    /// </summary>
    public async Task<(Token token, User user)> RegisterWithCompanyAsync(User user, string password, Guid? companyId)
    {
        var existingUser = await _userRepository.GetSingleAsync(u => u.Email == user.Email, tracking: false);
        if (existingUser is not null)
            throw AppErrors.EmailAlreadyExists;

        // companyId null ise yeni şirket oluştur, aksi halde verilen şirket ID'sini kullan
        Guid assignedCompanyId;
        if (companyId.HasValue && companyId.Value != Guid.Empty)
        {
            // Şirketin var olup olmadığını kontrol et
            var company = await _companyRepository.GetByIdAsync(companyId.Value);
            if (company is null)
                throw AppErrors.CompanyNotFound;

            // Plan kullanıcı limiti kontrolü
            await _planValidationService.ValidateMaxUserCountAsync(companyId.Value);

            assignedCompanyId = companyId.Value;
        }
        else
        {
            // Otomatik şirket oluştur
            var newCompany = await CreateCompanyForUserAsync(user);
            assignedCompanyId = newCompany.Id;
        }

        user.Id = Guid.NewGuid();
        user.CompanyId = assignedCompanyId;
        user.UserTypeCode = "M"; // Manager olarak ata
        user.PasswordHashed = HashPassword(password);
        user.Password = string.Empty;
        user.CreatedDate = DateTime.Now;
        user.UpdatedDate = DateTime.Now;
        user.LastLoginDate = DateTime.Now;
        user.IsBlocked = false;
        user.IsMailConfirmed = false;

        var token = await _tokenService.CreateAccessTokenAsync(user);
        user.RefreshToken = token.RefreshToken;

        var refreshMinutes = int.Parse(_configuration["Token:RefreshTokenExpirationMinutes"]!);
        user.RefreshTokenEndDate = token.Expiration.AddMinutes(refreshMinutes);

        await _userRepository.AddAsync(user);
        await _userRepository.SaveChangesAsync();

        // Yeni şirket oluşturulduysa tüm varsayılan verileri oluştur, aksi halde sadece rol ata
        if (!companyId.HasValue || companyId.Value == Guid.Empty)
        {
            await InitializeNewCompanyAsync(assignedCompanyId, user.Id);
        }
        else
        {
            await AssignCustomerRoleAsync(user.Id);
        }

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
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _companyRepository.AddAsync(company);
        await _companyRepository.SaveChangesAsync();

        // Create default company settings for the newly created company
        try
        {
            var companySetting = new CompanySetting
            {
                Id = Guid.NewGuid(),
                CompanyId = company.Id,
                IsTwoFactorAuthEnabled = false,
                IsAutoReplyEnabled = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _companySettingRepository.AddAsync(companySetting);
            await _companySettingRepository.SaveChangesAsync();
        }
        catch
        {
            // If creating company settings fails, do not block user registration.
            // Log in real implementation if needed.
        }

        return company;
    }

    private static readonly Guid TrialPlanId = Guid.Parse("9C64F00A-B219-40E3-A69E-C79C9E56B863");
    private const int TrialDurationDays = 14;

    /// <summary>
    /// Yeni oluşturulan şirket için deneme aboneliğini başlatır.
    /// </summary>
    private async Task CreateTrialSubscriptionAsync(Guid companyId)
    {
        try
        {
            var now = DateTime.Now;
            var subscription = new Subscription
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                PlanId = TrialPlanId,
                StartDate = now,
                EndDate = now.AddDays(TrialDurationDays),
                IsActive = true,
                IsCancelled = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _subscriptionRepository.AddAsync(subscription);
            await _subscriptionRepository.SaveChangesAsync();
        }
        catch
        {
            // Deneme aboneliği oluşturulamazsa kayıt işlemi engellenmez
        }
    }

    /// <summary>
    /// Yeni şirket için varsayılan segment, tag, kısayol ve takım verilerini oluşturur.
    /// </summary>
    private async Task CreateDefaultCompanyDataAsync(Guid companyId, Guid userId)
    {
        try
        {
            var now = DateTime.Now;

            // Varsayılan segmentler
            var segments = new List<Segment>
            {
                new() { Id = Guid.NewGuid(), CompanyId = companyId, UserId = userId, Name = "VIP", Description = "VIP müşteriler", ColorCode = "#FFD700", IsBlocked = false, CreatedDate = now, UpdatedDate = now },
                new() { Id = Guid.NewGuid(), CompanyId = companyId, UserId = userId, Name = "Yeni Müşteri", Description = "Yeni kayıt olan müşteriler", ColorCode = "#4CAF50", IsBlocked = false, CreatedDate = now, UpdatedDate = now },
                new() { Id = Guid.NewGuid(), CompanyId = companyId, UserId = userId, Name = "Potansiyel", Description = "Potansiyel müşteriler", ColorCode = "#2196F3", IsBlocked = false, CreatedDate = now, UpdatedDate = now },
            };
            await _segmentRepository.AddRangeAsync(segments);
            await _segmentRepository.SaveChangesAsync();

            // Varsayılan taglar
            var tags = new List<Tag>
            {
                new() { Id = Guid.NewGuid(), CompanyId = companyId, UserId = userId, Name = "Acil", ColorCode = "#F44336", IsBlocked = false, CreatedDate = now, UpdatedDate = now },
                new() { Id = Guid.NewGuid(), CompanyId = companyId, UserId = userId, Name = "Takip", ColorCode = "#FF9800", IsBlocked = false, CreatedDate = now, UpdatedDate = now },
                new() { Id = Guid.NewGuid(), CompanyId = companyId, UserId = userId, Name = "Çözüldü", ColorCode = "#4CAF50", IsBlocked = false, CreatedDate = now, UpdatedDate = now },
            };
            await _tagRepository.AddRangeAsync(tags);
            await _tagRepository.SaveChangesAsync();

            // Varsayılan kısayol tipi
            var shortcutType = new ShortcutType
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = "Genel",
                Description = "Genel kısayollar",
                ColorCode = "#607D8B",
                IsBlocked = false,
                CreatedDate = now,
                UpdatedDate = now
            };
            await _shortcutTypeRepository.AddAsync(shortcutType);
            await _shortcutTypeRepository.SaveChangesAsync();

            // Varsayılan kısayollar
            var shortcuts = new List<Shortcut>
            {
                new() { Id = Guid.NewGuid(), UserId = userId, CompanyId = companyId, ShortcutTypeId = shortcutType.Id, Name = "Karşılama", ShortCode = "/merhaba", Content = "Merhaba! Size nasıl yardımcı olabilirim?", IsShared = true, IsBlocked = false, CreatedDate = now, UpdatedDate = now },
                new() { Id = Guid.NewGuid(), UserId = userId, CompanyId = companyId, ShortcutTypeId = shortcutType.Id, Name = "Teşekkür", ShortCode = "/tesekkur", Content = "Teşekkür ederiz, iyi günler dileriz!", IsShared = true, IsBlocked = false, CreatedDate = now, UpdatedDate = now },
                new() { Id = Guid.NewGuid(), UserId = userId, CompanyId = companyId, ShortcutTypeId = shortcutType.Id, Name = "Kargo", ShortCode = "/kargo", Content = "Kargo takip numaranız tarafınıza iletilecektir.", IsShared = true, IsBlocked = false, CreatedDate = now, UpdatedDate = now },
                new() { Id = Guid.NewGuid(), UserId = userId, CompanyId = companyId, ShortcutTypeId = shortcutType.Id, Name = "İade", ShortCode = "/iade", Content = "İade süreciniz başlatılmıştır. En kısa sürede bilgilendirileceksiniz.", IsShared = true, IsBlocked = false, CreatedDate = now, UpdatedDate = now },
            };
            await _shortcutRepository.AddRangeAsync(shortcuts);
            await _shortcutRepository.SaveChangesAsync();

            // Varsayılan takım
            var team = new Team
            {
                Id = Guid.NewGuid(),
                CreatorId = userId,
                CompanyId = companyId,
                TeamName = "Genel",
                ProfilePictureUrl = null,
                IsBlocked = false,
                CreatedDate = now,
                UpdatedDate = now
            };
            await _teamRepository.AddAsync(team);
            await _teamRepository.SaveChangesAsync();

            // Oluşturan kullanıcıyı takım üyesi olarak kaydet
            var teamUser = new TeamUser
            {
                Id = Guid.NewGuid(),
                TeamId = team.Id,
                UserId = userId,
                CompanyId = companyId,
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            };
            await _teamUserRepository.AddAsync(teamUser);
            await _teamUserRepository.SaveChangesAsync();
        }
        catch
        {
            // Varsayılan veri oluşturma başarısız olsa bile kayıt işlemi engellenmez
        }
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
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _roleUserRepository.AddAsync(roleUser);
        await _roleUserRepository.SaveChangesAsync();
    }

    /// <summary>
    /// RefreshToken ile yeni AccessToken ve RefreshToken döner.
    /// </summary>
    public async Task<(Token token, User user, Subscription? subscription)> RefreshTokenLoginAsync(string refreshToken)
    {
        var user = await _userRepository.GetSingleAsync(u => u.RefreshToken == refreshToken, tracking: true);
        if (user is null || user.RefreshTokenEndDate <= DateTime.Now)
            throw AppErrors.InvalidRefreshToken;

        var token = await _tokenService.CreateAccessTokenAsync(user);
        await UpdateRefreshTokenAsync(user, token);

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        var subscription = await GetActiveSubscriptionOrDefaultAsync(user.CompanyId);

        return (token, user, subscription);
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

            var loginUrl = _configuration["App:LoginUrl"] ?? "#";

            await _mailSettingService.SendRegisterMailAsync(new SendRegisterMailRequest(
                MailSettingId: defaultSetting.Id,
                To: user.Email,
                UserName: $"{user.Name} {user.LastName}",
                Email: user.Email,
                RegisterDate: DateTime.Now.ToString("dd.MM.yyyy"),
                LoginUrl: loginUrl));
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
        var now = DateTime.Now;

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

        if (invitation.ExpiredDate < DateTime.Now)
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

        // Plan kullanıcı limiti kontrolü
        await _planValidationService.ValidateMaxUserCountAsync(request.CompanyId);

        var now = DateTime.Now;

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

    /// <summary>
    /// Şirketin aktif aboneliğini Plan bilgisiyle birlikte döner. Bulunamazsa null döner.
    /// </summary>
    private async Task<Subscription?> GetActiveSubscriptionOrDefaultAsync(Guid? companyId)
    {
        if (!companyId.HasValue || companyId.Value == Guid.Empty)
            return null;

        return await _subscriptionRepository
            .GetWhere(s => s.CompanyId == companyId.Value && s.IsActive && !s.IsCancelled && s.EndDate >= DateTime.Now, tracking: false)
            .Include(s => s.Plan)
            .FirstOrDefaultAsync();
    }

    private string HashPassword(string password)
    {
        var key = _configuration["Token:SecurityKey"]!;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));

        return Convert.ToBase64String(hash);
    }

    /// <summary>
    /// Önceden tanımlı bilgilerle test hesabı oluşturur.
    /// Her çağrıda benzersiz e-posta ile yeni bir test kullanıcısı ve şirket oluşturur.
    /// </summary>
    public async Task<(Token token, User user, string email, string password)> CreateTestAccountAsync()
    {
        var timestamp = DateTime.Now.Ticks;
        var testEmail = $"test_{timestamp}@aimessage.test";
        const string testPassword = "Test1234!";

        var user = new User
        {
            Name = "Test",
            LastName = "Kullanıcı",
            Email = testEmail
        };

        var company = await CreateCompanyForUserAsync(user);

        user.Id = Guid.NewGuid();
        user.CompanyId = company.Id;
        user.UserTypeCode = "M";
        user.PasswordHashed = HashPassword(testPassword);
        user.Password = string.Empty;
        user.CreatedDate = DateTime.Now;
        user.UpdatedDate = DateTime.Now;
        user.LastLoginDate = DateTime.Now;
        user.IsBlocked = false;
        user.IsMailConfirmed = false;

        var token = await _tokenService.CreateAccessTokenAsync(user);
        user.RefreshToken = token.RefreshToken;

        var refreshMinutes = int.Parse(_configuration["Token:RefreshTokenExpirationMinutes"]!);
        user.RefreshTokenEndDate = token.Expiration.AddMinutes(refreshMinutes);

        await _userRepository.AddAsync(user);
        await _userRepository.SaveChangesAsync();

        await InitializeNewCompanyAsync(company.Id, user.Id);

        return (token, user, testEmail, testPassword);
    }

    /// <summary>
    /// Yeni şirket kaydı sonrası tüm varsayılan verileri oluşturur:
    /// Customer rolü ataması, varsayılan segment/tag/kısayol/takım, AI asistanı ve deneme aboneliği.
    /// </summary>
    private async Task InitializeNewCompanyAsync(Guid companyId, Guid userId)
    {
        await AssignCustomerRoleAsync(userId);
        await CreateDefaultCompanyDataAsync(companyId, userId);
        await CreateDefaultAiAssistantAsync(companyId, userId);
        await CreateTrialSubscriptionAsync(companyId);
        await CreateTestCustomerAsync(companyId, userId);
    }

    /// <summary>
    /// Yeni şirket için varsayılan AI asistanı oluşturur.
    /// İlk aktif AiProvider ve AiModel kullanılır.
    /// </summary>
    private async Task CreateDefaultAiAssistantAsync(Guid companyId, Guid userId)
    {
        try
        {
            var aiProvider = await _aiProviderRepository
                .GetWhere(p => !p.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (aiProvider is null)
                return;

            var aiModel = await _aiModelRepository
                .GetWhere(m => m.AiProviderId == aiProvider.Id && !m.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (aiModel is null)
                return;

            var now = DateTime.Now;
            var aiAssistant = new AiAssistant
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                CompanyId = companyId,
                Name = "Varsayılan Asistan",
                AiProviderId = aiProvider.Id,
                AiModelId = aiModel.Id,
                IsBlocked = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _aiAssistantRepository.AddAsync(aiAssistant);
            await _aiAssistantRepository.SaveChangesAsync();
        }
        catch
        {
            // Varsayılan AI asistanı oluşturulamazsa kayıt işlemi engellenmez
        }
    }

    /// <summary>
    /// Yeni şirket için test müşterisi oluşturur.
    /// İlk aktif SocialMediaAccount kullanılır, CustomerTypeId olarak TEST atanır.
    /// </summary>
    private async Task CreateTestCustomerAsync(Guid companyId, Guid userId)
    {
        try
        {
            var socialMediaAccount = await _socialMediaAccountRepository
                .GetWhere(s => !s.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (socialMediaAccount is null)
                return;

            var now = DateTime.Now;

            var customer = new Customer
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                SocialMediaAccountId = socialMediaAccount.Id,
                CompanyId = companyId,
                CustomerTypeId = CustomerTypeDefaults.Test,
                PlatformAccountId = $"test_{companyId:N}",
                PlatformUsername = "Test Müşterisi",
                PlatformName = "Test",
                Status = 1,
                IsBlocked = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _customerRepository.AddAsync(customer);
            await _customerRepository.SaveChangesAsync();

            var customerDescription = new CustomerDescription
            {
                Id = Guid.NewGuid(),
                CustomerId = customer.Id,
                LangCode = "tr",
                FirstName = "Test",
                LastName = "Müşterisi",
                Description = "Kayıt sırasında otomatik oluşturulan test müşterisi",
                CreatedDate = now,
                UpdatedDate = now
            };

            await _customerDescriptionRepository.AddAsync(customerDescription);
            await _customerDescriptionRepository.SaveChangesAsync();
        }
        catch
        {
            // Test müşterisi oluşturulamazsa kayıt işlemi engellenmez
        }
    }

    /// <summary>
    /// Belirtilen şirket ve kullanıcı için test müşterisi oluşturur.
    /// </summary>
    public async Task<(Customer customer, CustomerDescription description)> CreateTestCustomerForCompanyAsync(Guid companyId, Guid userId)
    {
        var company = await _companyRepository.GetByIdAsync(companyId);
        if (company is null)
            throw AppErrors.CompanyNotFound;

        var socialMediaAccount = await _socialMediaAccountRepository
            .GetWhere(s => !s.IsBlocked, tracking: false)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Aktif sosyal medya hesabı bulunamadı.");

        var now = DateTime.Now;

        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SocialMediaAccountId = socialMediaAccount.Id,
            CompanyId = companyId,
            CustomerTypeId = CustomerTypeDefaults.Test,
            PlatformAccountId = $"test_{companyId:N}_{now.Ticks}",
            PlatformUsername = "Test Müşterisi",
            PlatformName = "Test",
            Status = 1,
            IsBlocked = false,
            CreatedDate = now,
            UpdatedDate = now
        };

        await _customerRepository.AddAsync(customer);
        await _customerRepository.SaveChangesAsync();

        var customerDescription = new CustomerDescription
        {
            Id = Guid.NewGuid(),
            CustomerId = customer.Id,
            LangCode = "tr",
            FirstName = "Test",
            LastName = "Müşterisi",
            Description = "Endpoint üzerinden oluşturulan test müşterisi",
            CreatedDate = now,
            UpdatedDate = now
        };

        await _customerDescriptionRepository.AddAsync(customerDescription);
        await _customerDescriptionRepository.SaveChangesAsync();

        return (customer, customerDescription);
    }
}
