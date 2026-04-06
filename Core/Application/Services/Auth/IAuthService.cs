using System;
using System.Threading.Tasks;
using Application.DTOs.RegisterInvitation;
using Domain.Entities;

namespace Application.Services
{
    public interface IAuthService
    {
        Task<(Token token, User user, Subscription? subscription)> LoginAsync(string email, string password);
        Task<(Token token, User user)> RegisterAsync(User user, string password);

        /// <summary>
        /// Şirket ID'si ile yeni kullanıcı kaydı yapar.
        /// </summary>
        Task<(Token token, User user)> RegisterWithCompanyAsync(User user, string password, Guid? companyId);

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

        /// <summary>
        /// Belirtilen şirket ve kullanıcı için test müşterisi oluşturur.
        /// </summary>
        Task<(Customer customer, CustomerDescription description)> CreateTestCustomerForCompanyAsync(Guid companyId, Guid userId);
    }
}
