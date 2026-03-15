using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services
{
    public interface ITokenService
    {
        Task<Token> CreateAccessTokenAsync(User user);
        Task<string> CreateRefreshTokenAsync();
    }
}
