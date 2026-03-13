using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface IAuthService
    {
        Task<Token> LoginAsync(string email, string password);
        Task<Token> RegisterAsync(User user, string password);
        Task<Token> RefreshTokenLoginAsync(string refreshToken);
    }
}
