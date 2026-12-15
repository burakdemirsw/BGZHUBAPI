using System;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface ITokenService
    {
        /// <summary>
        /// AccessToken ve RefreshToken üretir. <paramref name="sessionId"/> token'a yazılır ve her istekte kullanıcının geçerli
        /// oturumuyla karşılaştırılır (<see cref="IUserSessionService"/>).
        /// </summary>
        Task<Token> CreateAccessTokenAsync(User user, Guid? sessionId = null);
        Task<string> CreateRefreshTokenAsync();
    }
}
