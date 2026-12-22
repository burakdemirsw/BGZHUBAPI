using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Auth;
using Application.DTOs.RoleUser;
using Application.DTOs.RegisterInvitation;
using Application.Helpers;
using Application.DTOs.User;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Register, Login ve RefreshToken işlemlerini yürüten servis.
    /// </summary>
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IRoleRepository _roleRepository;
        private readonly IRoleUserRepository _roleUserRepository;
        private readonly IRegisterInvitationRepository _registerInvitationRepository;
        private readonly ISubscriptionRepository _subscriptionRepository;
        private readonly ITokenService _tokenService;
        private readonly IUserSessionService _userSessions;
        private readonly IAppService _appService;
        private readonly IPushNotificationService _pushNotificationService;
        private readonly ISubscriptionLifecycleService _subscriptionLifecycle;
        private readonly ITwoFactorLoginService _twoFactorLogin;
        private readonly IPasswordResetCodeService _passwordResetCodes;
        private readonly IUserMailer _userMailer;
        private readonly ILogger<AuthService> _logger;
        private readonly IConfiguration _configuration;
        private readonly ILoginAttemptGuard _loginAttempts;
        private readonly IPasswordHasher<User> _passwordHasher;

        /// <summary>Yanlış şifrede bekleme başlamadan önce kalan hak bu kadar ya da azsa cevapta söylenir.</summary>
        private const int WarnWhenAttemptsLeft = 2;

        public AuthService(
            IUserRepository userRepository,
            ICompanyRepository companyRepository,
            IRoleRepository roleRepository,
            IRoleUserRepository roleUserRepository,
            IRegisterInvitationRepository registerInvitationRepository,
            ISubscriptionRepository subscriptionRepository,
            ITokenService tokenService,
            IUserSessionService userSessions,
            IAppService appService,
            IPushNotificationService pushNotificationService,
            ISubscriptionLifecycleService subscriptionLifecycle,
            ITwoFactorLoginService twoFactorLogin,
            IPasswordResetCodeService passwordResetCodes,
            IUserMailer userMailer,
            ILogger<AuthService> logger,
            IConfiguration configuration,
            ILoginAttemptGuard loginAttempts)
        {
            _userRepository = userRepository;
            _companyRepository = companyRepository;
            _roleRepository = roleRepository;
            _roleUserRepository = roleUserRepository;
            _registerInvitationRepository = registerInvitationRepository;
            _subscriptionRepository = subscriptionRepository;
            _tokenService = tokenService;
            _userSessions = userSessions;
            _appService = appService;
            _pushNotificationService = pushNotificationService;
            _subscriptionLifecycle = subscriptionLifecycle;
            _twoFactorLogin = twoFactorLogin;
            _passwordResetCodes = passwordResetCodes;
            _userMailer = userMailer;
            _logger = logger;
            _configuration = configuration;
            _loginAttempts = loginAttempts;
            _passwordHasher = new PasswordHasher<User>();
        }

        public async Task<LoginResult> LoginAsync(string email, string password, string? applicationCode = null)
        {
            var user = await GetUserByCredentialsAsync(email, password);

            // Kimlik doğrulandıktan sonra kontrol edilir: şifresi yanlış olana uygulama üyeliği sızdırılmaz.
            // Kod göndermeyen eski istemciler yalnızca e-posta/şifre ile girer.
            if (!string.IsNullOrWhiteSpace(applicationCode))
                await _appService.EnsureUserCanAccessAsync(user.Id, applicationCode);

            if (await _twoFactorLogin.IsRequiredAsync(user))
                return new LoginResult(null, await _twoFactorLogin.StartAsync(user));

            return new LoginResult(await OpenSessionAsync(user), null);
        }

        /// <inheritdoc />
        public async Task<LoginSession> CompleteTwoFactorLoginAsync(Guid challengeId, string? code)
            => await OpenSessionAsync(await GetUserByCodeAsync(challengeId, code));

        /// <inheritdoc />
        public async Task<TwoFactorChallengeResponse> StartSystemAdminLoginAsync(string email, string password)
        {
            var user = await GetUserByCredentialsAsync(email, password);
            if (!await IsActiveSystemAdminAsync(user.Id))
                throw AppErrors.SystemAdminRequired;

            return await _twoFactorLogin.StartAsync(user);
        }

        /// <inheritdoc />
        public async Task<User> CompleteSystemAdminLoginAsync(Guid challengeId, string? code)
        {
            var user = await GetUserByCodeAsync(challengeId, code);

            // Kod, rolü aramayan panel girişinden de gelmiş olabilir
            if (!await IsActiveSystemAdminAsync(user.Id))
                throw AppErrors.SystemAdminRequired;

            return user;
        }

        /// <inheritdoc />
        public Task<bool> IsActiveSystemAdminAsync(Guid userId, CancellationToken cancellationToken = default)
            => _roleUserRepository
                .GetWhere(ru => ru.UserId == userId && ru.Role.RoleDescription == RoleNames.SystemAdmin && !ru.User.IsBlocked, tracking: false)
                .AnyAsync(cancellationToken);

        /// <summary>E-posta / şifresi doğru ve engellenmemiş kullanıcıyı döner.</summary>
        private async Task<User> GetUserByCredentialsAsync(string email, string password)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                throw AppErrors.InvalidCredentials;

            var normalizedEmail = email.Trim().ToLowerInvariant();

            // Bekleme sürerken şifreye bakılmaz (doğru şifre de kabul edilmez), deneme sayılmaz
            var wait = _loginAttempts.GetRemainingWait(normalizedEmail);
            if (wait > TimeSpan.Zero)
                throw AppErrors.LoginAttemptsExceeded(wait);

            var user = await _userRepository.GetSingleAsync(u => u.Email.ToLower() == normalizedEmail, tracking: true);

            // Kayıtlı olmayan adres de sayılır: kayıtlı olanla aynı cevabı alır, hangi adresin kayıtlı olduğu anlaşılmaz
            if (user is null || !ValidatePassword(user, password))
            {
                var failure = _loginAttempts.RegisterFailure(normalizedEmail);
                if (failure.Wait > TimeSpan.Zero)
                {
                    // Hesap sahibine haber: seride bir kez (uzayan beklemelerde yeniden gitmez); mail kuyruğa yazılır
                    if (failure.IsFirstWait && user is not null)
                        await _userMailer.LoginAttemptsExceededAsync(user.Id, failure.Wait);

                    throw AppErrors.LoginAttemptsExceeded(failure.Wait);
                }

                throw failure.AttemptsLeft <= WarnWhenAttemptsLeft
                    ? AppErrors.InvalidCredentialsWithAttemptsLeft(failure.AttemptsLeft)
                    : AppErrors.InvalidCredentials;
            }

            _loginAttempts.Reset(normalizedEmail);

            if (user.IsBlocked)
                throw AppErrors.UserBlocked;

            return user;
        }

        /// <summary>E-postaya gönderilen kodu tüketir ve girişin sahibi, engellenmemiş kullanıcıyı döner.</summary>
        private async Task<User> GetUserByCodeAsync(Guid challengeId, string? code)
        {
            var userId = await _twoFactorLogin.VerifyAsync(challengeId, code);

            var user = await _userRepository.GetSingleAsync(u => u.Id == userId, tracking: true)
                ?? throw AppErrors.TwoFactorExpired;

            // Kod beklenirken engellenmiş olabilir
            if (user.IsBlocked)
                throw AppErrors.UserBlocked;

            return user;
        }

        /// <summary>
        /// Kimliği doğrulanmış kullanıcıya token verir ve son giriş tarihini yazar. Hesap başka bir cihazda açıksa oradaki
        /// oturum kapanır.
        /// </summary>
        private async Task<LoginSession> OpenSessionAsync(User user)
        {
            var sessionId = Guid.NewGuid();
            var token = await _tokenService.CreateAccessTokenAsync(user, sessionId);
            await UpdateRefreshTokenAsync(user, token);

            user.LastLoginDate = DateTime.Now;
            user.UpdatedDate = DateTime.Now;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();

            var subscription = await GetActiveSubscriptionOrDefaultAsync(user.CompanyId);
            var loginFlow = user.CompanyId is { } companyId
                ? await _companyRepository.GetWhere(c => c.Id == companyId, tracking: false).Select(c => c.LoginFlowCode).FirstOrDefaultAsync()
                : null;

            // En sonda: giriş yarıda kalırsa diğer cihazın oturumu kapanmasın
            await _userSessions.StartAsync(user.Id, sessionId);
            return new LoginSession(token, user, subscription, loginFlow);
        }

        public async Task<(Token token, User user)> RegisterAsync(User user, string password, string? applicationCode = null)
        {
            var result = await RegisterNewCompanyAsync(user, password, applicationCode);
            await _userMailer.WelcomeAsync(result.user.Id);
            return result;
        }

        private async Task<(Token token, User user)> RegisterNewCompanyAsync(User user, string password, string? applicationCode = null)
        {
            ArgumentNullException.ThrowIfNull(user);
            if (string.IsNullOrWhiteSpace(user.Email) || string.IsNullOrWhiteSpace(password))
                throw AppErrors.InvalidCredentials;

            var normalizedEmail = user.Email.Trim().ToLowerInvariant();
            var existingUser = await _userRepository.GetSingleAsync(u => u.Email.ToLower() == normalizedEmail, tracking: false);
            if (existingUser is not null)
                throw AppErrors.EmailAlreadyExists;

            // Şirket/kullanıcı açılmadan önce doğrulanır: geçersiz kodla ya da varsayılan rol yokken yarım kayıt kalmaz.
            // Kodu verilen uygulama aktif olduğu için kullanıcı ona da GrantDefaultAccessAsync'te bağlanır.
            if (!string.IsNullOrWhiteSpace(applicationCode))
                await _appService.GetActiveApplicationIdAsync(applicationCode);
            var defaultRoleId = await GetDefaultRoleIdAsync();

            var company = await CreateCompanyForUserAsync(user);
            var now = DateTime.Now;

            user.Id = Guid.NewGuid();
            user.CompanyId = company.Id;
            user.UserTypeCode = string.IsNullOrWhiteSpace(user.UserTypeCode) ? "M" : user.UserTypeCode;
            user.Email = user.Email.Trim();
            user.PasswordHashed = HashPassword(password);
            user.Password = string.Empty;
            user.CreatedDate = now;
            user.UpdatedDate = now;
            user.LastLoginDate = now;
            user.IsBlocked = false;
            user.IsMailConfirmed = false;

            var token = await _tokenService.CreateAccessTokenAsync(user);
            await UpdateRefreshTokenAsync(user, token);

            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();

            await GrantDefaultAccessAsync(user.Id, defaultRoleId);

            return (token, user);
        }

        /// <summary>
        /// Şirkete kullanıcı ekleme: <see cref="RegisterAsync"/> her kayıtta yeni şirket açtığı için (dışarıdan üyelik)
        /// burada şirket isteği yapan personelin kaydından alınır ve kayıt <see cref="RegisterWithCompanyAsync"/> ile açılır.
        /// </summary>
        public async Task<User> CreateCompanyUserAsync(CreateUserRequest request, Guid requestedByUserId)
        {
            ArgumentNullException.ThrowIfNull(request);

            var requester = await _userRepository.GetByIdAsync(requestedByUserId)
                ?? throw AppErrors.UserNotFound;

            // Şirketsiz kullanıcının isteği RegisterWithCompanyAsync'te yeni şirket açtırırdı; bu uç şirket açmaz.
            if (requester.CompanyId is not { } companyId || companyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;

            EnsureNewPasswordValid(request.Password);

            var user = new User
            {
                Name = request.Name.Trim(),
                LastName = request.LastName.Trim(),
                Email = request.Email.Trim(),
                Gender = request.Gender,
                PhotoUrl = request.PhotoUrl,
                PhoneNumber = request.PhoneNumber
            };

            var (_, createdUser) = await RegisterWithCompanyAsync(user, request.Password, companyId);
            await _userMailer.AddedToCompanyAsync(createdUser.Id);
            return createdUser;
        }

        /// <inheritdoc />
        public async Task<User> CreateUserForCompanyAsync(AdminCreateUserRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            // Boş şirket RegisterWithCompanyAsync'te yeni şirket açtırırdı
            if (request.CompanyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;

            EnsureNewPasswordValid(request.Password);

            var user = new User
            {
                Name = request.Name.Trim(),
                LastName = request.LastName.Trim(),
                Email = request.Email.Trim(),
                Gender = request.Gender,
                PhotoUrl = request.PhotoUrl,
                PhoneNumber = request.PhoneNumber
            };

            var (_, createdUser) = await RegisterWithCompanyAsync(user, request.Password, request.CompanyId);
            await _userMailer.AddedToCompanyAsync(createdUser.Id);
            return createdUser;
        }

        /// <inheritdoc />
        public async Task ResetUserPasswordAsync(Guid userId, string newPassword, Guid requestedByUserId)
        {
            if (userId == requestedByUserId)
                throw AppErrors.UserCannotResetOwnPassword;

            EnsureNewPasswordValid(newPassword);

            var user = await _userRepository.GetSingleAsync(u => u.Id == userId, tracking: true)
                ?? throw AppErrors.UserNotFound;

            await SetNewPasswordAsync(user, newPassword);
        }

        /// <inheritdoc />
        public async Task ResetPasswordWithCodeAsync(string email, string? code, string newPassword)
        {
            // Önce şifre kuralına bakılır: kurala uymayan şifre yüzünden kod harcanmasın
            EnsureNewPasswordValid(newPassword);

            var normalizedEmail = email.Trim().ToLowerInvariant();
            var user = await _userRepository.GetSingleAsync(u => u.Email.ToLower() == normalizedEmail, tracking: true);
            if (user is null || user.IsBlocked)
                throw AppErrors.PasswordResetCodeInvalid;

            await _passwordResetCodes.VerifyAsync(user.Id, code);
            await SetNewPasswordAsync(user, newPassword);
        }

        /// <summary>Yeni şifreyi kaydeder ve kullanıcıyı bütün cihazlarda çıkarır; şifre değiştiren her yol buradan geçer.</summary>
        private async Task SetNewPasswordAsync(User user, string newPassword)
        {
            user.PasswordHashed = HashPassword(newPassword);
            user.Password = string.Empty;
            // Refresh token silinir: eski oturum yenilenemez, kullanıcı yeni şifreyle girer
            user.RefreshToken = string.Empty;
            user.RefreshTokenEndDate = DateTime.Now;
            user.UpdatedDate = DateTime.Now;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();

            await _userSessions.CloseAllAsync(user.Id);
            await _userMailer.PasswordChangedAsync(user.Id);

            // Yanlış şifre beklemesi kalkar: kullanıcı yeni şifresiyle hemen girer
            _loginAttempts.Reset(user.Email);

            // Telefon bildirimleri de kapanır: eski cihazlara şirketin bildirimleri gitmez, kullanıcı girince yeniden açar
            await _pushNotificationService.RemoveAllAsync(user.Id);
        }

        private static void EnsureNewPasswordValid(string? password)
        {
            if (!PasswordPolicy.IsValid(password))
                throw AppErrors.NewPasswordInvalid(PasswordPolicy.MinLength, PasswordPolicy.MaxLength);
        }

        public async Task<(Token token, User user)> RegisterWithCompanyAsync(User user, string password, Guid? companyId)
        {
            ArgumentNullException.ThrowIfNull(user);
            if (string.IsNullOrWhiteSpace(user.Email) || string.IsNullOrWhiteSpace(password))
                throw AppErrors.InvalidCredentials;

            var normalizedEmail = user.Email.Trim().ToLowerInvariant();
            var existingUser = await _userRepository.GetSingleAsync(u => u.Email.ToLower() == normalizedEmail, tracking: false);
            if (existingUser is not null)
                throw AppErrors.EmailAlreadyExists;

            var defaultRoleId = await GetDefaultRoleIdAsync();

            Guid assignedCompanyId;
            if (companyId.HasValue && companyId.Value != Guid.Empty)
            {
                var existingCompany = await _companyRepository.GetByIdAsync(companyId.Value);
                if (existingCompany is null)
                    throw AppErrors.CompanyNotFound;

                assignedCompanyId = companyId.Value;
            }
            else
            {
                var createdCompany = await CreateCompanyForUserAsync(user);
                assignedCompanyId = createdCompany.Id;
            }

            var now = DateTime.Now;
            user.Id = Guid.NewGuid();
            user.CompanyId = assignedCompanyId;
            user.UserTypeCode = string.IsNullOrWhiteSpace(user.UserTypeCode) ? "M" : user.UserTypeCode;
            user.Email = user.Email.Trim();
            user.PasswordHashed = HashPassword(password);
            user.Password = string.Empty;
            user.CreatedDate = now;
            user.UpdatedDate = now;
            user.LastLoginDate = now;
            user.IsBlocked = false;
            user.IsMailConfirmed = false;

            var token = await _tokenService.CreateAccessTokenAsync(user);
            await UpdateRefreshTokenAsync(user, token);

            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();

            await GrantDefaultAccessAsync(user.Id, defaultRoleId);

            return (token, user);
        }

        public async Task<(Token token, User user, Domain.Entities.Subscription? subscription)> RefreshTokenLoginAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                throw AppErrors.InvalidRefreshToken;

            var user = await _userRepository.GetSingleAsync(u => u.RefreshToken == refreshToken, tracking: true);
            if (user is null || user.RefreshTokenEndDate <= DateTime.Now)
                throw AppErrors.InvalidRefreshToken;

            if (user.IsBlocked)
                throw AppErrors.UserBlocked;

            // Yenileme yeni giriş değildir, aynı oturum sürer (refresh token'ı zaten yalnız son giren cihaz bilir)
            var token = await _tokenService.CreateAccessTokenAsync(user, await _userSessions.GetActiveIdAsync(user.Id));
            await UpdateRefreshTokenAsync(user, token);

            user.UpdatedDate = DateTime.Now;
            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();

            var subscription = await GetActiveSubscriptionOrDefaultAsync(user.CompanyId);
            return (token, user, subscription);
        }

        public async Task<RegisterInvitationResponse> SendRegisterMailToUserAsync(SendRegisterInvitationRequest request, Guid invitedByUserId)
        {
            ArgumentNullException.ThrowIfNull(request);

            var existingUser = await _userRepository.GetSingleAsync(u => u.Email == request.Email, tracking: false);
            if (existingUser is not null)
                throw AppErrors.RegisterInvitationEmailAlreadyExists;

            var company = await _companyRepository.GetByIdAsync(request.CompanyId);
            if (company is null)
                throw AppErrors.CompanyNotFound;

            var now = DateTime.Now;
            var invitation = new RegisterInvitation
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                InvitedByUserId = invitedByUserId,
                Email = request.Email,
                Token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                IsUsed = false,
                UsedDate = null,
                ExpiredDate = now.AddDays(7),
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _registerInvitationRepository.AddAsync(invitation);
            await _registerInvitationRepository.SaveChangesAsync();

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

        public async Task<(Token token, User user)> RegisterWithInvitationAsync(RegisterWithInvitationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var invitation = await _registerInvitationRepository.GetSingleAsync(ri => ri.Token == request.Token, tracking: true);
            if (invitation is null)
                throw AppErrors.RegisterInvitationTokenInvalid;

            if (invitation.IsUsed)
                throw AppErrors.RegisterInvitationAlreadyUsed;

            if (!invitation.IsActive)
                throw AppErrors.RegisterInvitationNotFound;

            if (invitation.ExpiredDate < DateTime.Now)
                throw AppErrors.RegisterInvitationExpired;

            var existingUser = await _userRepository.GetSingleAsync(u => u.Email == request.Email, tracking: false);
            if (existingUser is not null)
                throw AppErrors.RegisterInvitationEmailAlreadyExists;

            var company = await _companyRepository.GetByIdAsync(invitation.CompanyId);
            if (company is null)
                throw AppErrors.CompanyNotFound;

            var defaultRoleId = await GetDefaultRoleIdAsync();

            var now = DateTime.Now;
            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                LastName = request.LastName,
                Email = request.Email,
                CompanyId = invitation.CompanyId,
                UserTypeCode = "U",
                PasswordHashed = HashPassword(request.Password),
                Password = string.Empty,
                CreatedDate = now,
                UpdatedDate = now,
                LastLoginDate = now,
                IsBlocked = false,
                IsMailConfirmed = false
            };

            var token = await _tokenService.CreateAccessTokenAsync(user);
            await UpdateRefreshTokenAsync(user, token);

            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();

            await GrantDefaultAccessAsync(user.Id, defaultRoleId);

            invitation.IsUsed = true;
            invitation.UsedDate = now;
            invitation.UpdatedDate = now;

            _registerInvitationRepository.Update(invitation);
            await _registerInvitationRepository.SaveChangesAsync();

            return (token, user);
        }

        public async Task<(Token token, User user, string email, string password)> CreateTestAccountAsync()
        {
            var email = $"test_{DateTime.Now.Ticks}@aimessage.test";
            const string password = "Test1234!";

            var user = new User
            {
                Name = "Test",
                LastName = "Kullanıcı",
                Email = email,
                Gender = "Unknown"
            };

            // Deneme hesabının adresi gerçek değildir, hoş geldiniz maili gönderilmez
            var (token, createdUser) = await RegisterNewCompanyAsync(user, password);
            return (token, createdUser, email, password);
        }

        private async Task<Company> CreateCompanyForUserAsync(User user)
        {
            var now = DateTime.Now;
            var company = new Company
            {
                Id = Guid.NewGuid(),
                Name = $"{user.Name} {user.LastName}".Trim(),
                Email = user.Email,
                IsBlocked = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _companyRepository.AddAsync(company);
            await _companyRepository.SaveChangesAsync();
            await StartTrialAsync(company.Id);

            return company;
        }

        /// <summary>Yeni şirkete deneme lisansı başlatır (tanımlıysa); başlatılamaması kaydı durdurmaz.</summary>
        private async Task StartTrialAsync(Guid companyId)
        {
            try
            {
                await _subscriptionLifecycle.StartTrialIfConfiguredAsync(companyId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Yeni şirkete deneme lisansı başlatılamadı: {CompanyId}", companyId);
            }
        }

        /// <summary>
        /// Yeni kullanıcıya verilen rolün Id'si. Kullanıcı / şirket açılmadan önce okunur: rol yoksa kayıt durur, eskisi
        /// gibi rolsüz (menüsüz) kullanıcı açılmaz.
        /// </summary>
        private async Task<Guid> GetDefaultRoleIdAsync()
        {
            var roleId = await _roleRepository
                .GetWhere(r => r.RoleDescription == RoleNames.CompanyAdmin, tracking: false)
                .Select(r => (Guid?)r.Id)
                .FirstOrDefaultAsync();

            return roleId ?? throw AppErrors.DefaultRoleNotFound;
        }

        /// <summary>
        /// Yeni kullanıcının erişimi; şirketin ilk kullanıcısında da alt kullanıcılarda da aynıdır: Şirket Yöneticisi
        /// rolü (bütün uygulamaların menüleri, eklentiler, şirket ayarları) ve aktif bütün uygulamalara bağ (Uygulamalar
        /// ekranındaki kutular). Kısıtlamayı Sistem Yöneticisi sonradan rol ve Uygulama Tanımları'ndan yapar.
        /// </summary>
        private async Task GrantDefaultAccessAsync(Guid userId, Guid roleId)
        {
            var now = DateTime.Now;
            await _roleUserRepository.AddAsync(new RoleUser
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoleId = roleId,
                CreatedDate = now,
                UpdatedDate = now
            });
            await _roleUserRepository.SaveChangesAsync();

            await _appService.LinkUserToActiveApplicationsAsync(userId);
        }

        private async Task<Domain.Entities.Subscription?> GetActiveSubscriptionOrDefaultAsync(Guid? companyId)
        {
            if (!companyId.HasValue || companyId.Value == Guid.Empty)
                return null;

            return await _subscriptionRepository
                .GetWhere(s => s.CompanyId == companyId.Value && s.IsActive && !s.IsCancelled && s.EndDate >= DateTime.Now, tracking: false)
                .Include(s => s.Plan)
                .OrderByDescending(s => s.EndDate)
                .FirstOrDefaultAsync();
        }

        private async Task UpdateRefreshTokenAsync(User user, Token token)
        {
            user.RefreshToken = token.RefreshToken;

            var refreshMinutesText = _configuration["Token:RefreshTokenExpirationMinutes"];
            if (!int.TryParse(refreshMinutesText, out var refreshMinutes))
                refreshMinutes = 20160;

            user.RefreshTokenEndDate = token.Expiration.AddMinutes(refreshMinutes);
            await Task.CompletedTask;
        }

        private bool ValidatePassword(User user, string password)
        {
            var hashedPassword = HashPassword(password);

            if (user.PasswordHashed == hashedPassword)
                return true;

            if (user.PasswordHashed == password || user.Password == password)
                return true;

            // Identity doğrulamasından önce: "pbkdf2$..." biçimi base64 değildir, Identity onu çözemez.
            var pbkdf2Result = VerifyPbkdf2(user.PasswordHashed, password, hashedPassword);
            if (pbkdf2Result.HasValue)
                return pbkdf2Result.Value;

            if (!string.IsNullOrWhiteSpace(user.PasswordHashed))
            {
                var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHashed, password);
                if (verifyResult != PasswordVerificationResult.Failed)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Destek Alanı'ndan (BgzSupport) aktarılan kullanıcıların şifre biçimi:
        /// "pbkdf2$tur$salt$hash" şifrenin kendisinden, "pbkdf2-legacy$tur$salt$hash" ise eski HMAC
        /// hash'inden (<see cref="HashPassword"/>, aynı Token:SecurityKey) türetilir. Biçim bu değilse null döner.
        /// </summary>
        private static bool? VerifyPbkdf2(string storedHash, string password, string legacyHash)
        {
            if (string.IsNullOrEmpty(storedHash))
                return null;

            var parts = storedHash.Split('$');
            if (parts.Length != 4 || (parts[0] != "pbkdf2" && parts[0] != "pbkdf2-legacy"))
                return null;

            if (!int.TryParse(parts[1], out var iterations) || iterations < 1)
                return false;

            byte[] salt, expected;
            try
            {
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            catch (FormatException)
            {
                return false;
            }

            if (salt.Length == 0 || expected.Length == 0)
                return false;

            var input = parts[0] == "pbkdf2-legacy" ? legacyHash : password;
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(input), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }

        private string HashPassword(string password)
        {
            var key = _configuration["Token:SecurityKey"] ?? "fallback-key";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(password));
            return Convert.ToBase64String(hash);
        }
    }
}
