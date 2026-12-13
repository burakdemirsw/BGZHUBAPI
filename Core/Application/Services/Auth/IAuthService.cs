using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Auth;
using Application.DTOs.RegisterInvitation;
using Application.DTOs.User;
using Domain.Entities;

namespace Application.Services
{
    public interface IAuthService
    {
        /// <summary>
        /// E-posta/şifre ile giriş yapar. <paramref name="applicationCode"/> verilirse kullanıcının o uygulamaya aktif erişimi olmalıdır;
        /// verilmezse yalnızca e-posta/şifre kontrol edilir. Kullanıcının şirketinde iki adımlı doğrulama açıksa oturum
        /// açılmaz: e-postaya kod gönderilir ve giriş <see cref="CompleteTwoFactorLoginAsync"/> ile tamamlanır.
        /// </summary>
        Task<LoginResult> LoginAsync(string email, string password, string? applicationCode = null);

        /// <summary>E-postaya gönderilen kodu doğrular ve oturumu açar.</summary>
        Task<LoginSession> CompleteTwoFactorLoginAsync(Guid challengeId, string? code);

        /// <summary>
        /// Yalnız Sistem Yöneticisi'ne açık sayfaların (API belgesi) girişi: e-posta / şifreyi ve rolü doğrular, şirket ayarına
        /// bakmadan her zaman e-postaya kod gönderir. Rolü olmayana kod gitmez (<c>AppErrors.SystemAdminRequired</c>).
        /// </summary>
        Task<TwoFactorChallengeResponse> StartSystemAdminLoginAsync(string email, string password);

        /// <summary>
        /// <see cref="StartSystemAdminLoginAsync"/> ile gönderilen kodu doğrular ve kullanıcıyı döner; token üretmez.
        /// </summary>
        Task<User> CompleteSystemAdminLoginAsync(Guid challengeId, string? code);

        /// <summary>Kullanıcı engellenmemiş bir Sistem Yöneticisi mi?</summary>
        Task<bool> IsActiveSystemAdminAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Yeni kullanıcı kaydı yapar. <paramref name="applicationCode"/> verilirse kullanıcı o uygulamaya bağlanır
        /// (uygulama yoksa veya pasifse kayıt açılmaz).
        /// </summary>
        Task<(Token token, User user)> RegisterAsync(User user, string password, string? applicationCode = null);

        /// <summary>
        /// Şirket ID'si ile yeni kullanıcı kaydı yapar.
        /// </summary>
        Task<(Token token, User user)> RegisterWithCompanyAsync(User user, string password, Guid? companyId);

        /// <summary>
        /// Personelin kendi şirketine kullanıcı ekler. Şirket istekten değil, <paramref name="requestedByUserId"/>
        /// kullanıcısının kaydından okunur; yeni şirket açılmaz. İsteği yapanın şirketi yoksa <c>AppErrors.CompanyNotFound</c>.
        /// </summary>
        Task<User> CreateCompanyUserAsync(CreateUserRequest request, Guid requestedByUserId);

        /// <summary>
        /// Sistem Yöneticisi'nin seçtiği şirkete kullanıcı ekler (yetki controller'da denetlenir). Şirket yoksa
        /// <c>AppErrors.CompanyNotFound</c>; şifre kurala uymuyorsa <c>AppErrors.NewPasswordInvalid</c>.
        /// </summary>
        Task<User> CreateUserForCompanyAsync(AdminCreateUserRequest request);

        /// <summary>
        /// Yöneticinin kullanıcıya yeni şifre vermesi (mevcut şifre sorulmaz; yetki controller'da denetlenir). Kullanıcının
        /// refresh token'ı silinir: oturumu yenilenmez, süresi dolunca yeni şifreyle girer. Kendi şifresi
        /// <c>AppErrors.UserCannotResetOwnPassword</c>, kurala uymayan şifre <c>AppErrors.NewPasswordInvalid</c>.
        /// </summary>
        Task ResetUserPasswordAsync(Guid userId, string newPassword, Guid requestedByUserId);

        /// <summary>
        /// Şifresini unutan kullanıcı, e-postasına gelen kodla yeni şifresini belirler. Oturum açılmaz; kullanıcı yeni
        /// şifreyle girer (iki adımlı doğrulama açıksa kodu yine sorulur). Adres kayıtlı değilse, kullanıcı engelliyse ya da
        /// kod geçersizse hep <c>AppErrors.PasswordResetCodeInvalid</c>.
        /// </summary>
        Task ResetPasswordWithCodeAsync(string email, string? code, string newPassword);

        Task<(Token token, User user, Subscription? subscription)> RefreshTokenLoginAsync(string refreshToken);

        /// <summary>
        /// Kayıt daveti oluşturur ve davet e-postası gönderir.
        /// </summary>
        Task<RegisterInvitationResponse> SendRegisterMailToUserAsync(SendRegisterInvitationRequest request, Guid invitedByUserId);

        /// <summary>
        /// Davet tokeni ile şirket altında yeni kullanıcı kaydı yapar.
        /// </summary>
        Task<(Token token, User user)> RegisterWithInvitationAsync(RegisterWithInvitationRequest request);

        /// <summary>
        /// Önceden tanımlı bilgilerle test hesabı oluşturur, AccessToken, RefreshToken, e-posta ve şifre döner.
        /// </summary>
        Task<(Token token, User user, string email, string password)> CreateTestAccountAsync();
    }
}
