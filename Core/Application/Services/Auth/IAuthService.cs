using System;
using System.Threading.Tasks;
using Application.DTOs.RegisterInvitation;
using Domain.Entities;

namespace Application.Services
{
    public interface IAuthService
    {
        Task<(Token token, User user)> LoginAsync(string email, string password);
        Task<(Token token, User user)> RegisterAsync(User user, string password);
        Task<(Token token, User user)> RefreshTokenLoginAsync(string refreshToken);

        /// <summary>
        /// Kayıt daveti oluşturur ve davet e-postası gönderir.
        /// </summary>
        Task<RegisterInvitationResponse> SendRegisterMailToUserAsync(SendRegisterInvitationRequest request, Guid invitedByUserId);

        /// <summary>
        /// Davet tokeni ile şirket altında yeni kullanıcı kaydı yapar.
        /// </summary>
        Task<(Token token, User user)> RegisterWithInvitationAsync(RegisterWithInvitationRequest request);
    }
}
