using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IAuthService
    {
        Task<(Token token, User user)> LoginAsync(string email, string password);
        Task<(Token token, User user)> RegisterAsync(User user, string password);
        Task<(Token token, User user)> RefreshTokenLoginAsync(string refreshToken);
    }
}
