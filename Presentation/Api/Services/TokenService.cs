using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Application.Helpers;
using Application.Services;
using Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace Api.Services;

/// <summary>
/// JWT AccessToken ve RefreshToken üreten servis.
/// </summary>
public class TokenService : ITokenService
{
    private readonly IConfiguration _configuration;

    public TokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Kullanıcı için JWT AccessToken ve RefreshToken oluşturur.
    /// </summary>
    public async Task<Token> CreateAccessTokenAsync(User user, Guid? sessionId = null)
    {
        var token = new Token();

        var minutes = int.Parse(_configuration["Token:AccessTokenExpirationMinutes"]!);
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Token:SecurityKey"]!));
        var signingCredentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        token.Expiration = DateTime.Now.AddMinutes(minutes);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, $"{user.Name} {user.LastName}")
        };
        if (sessionId is { } id)
            claims.Add(new Claim(TokenClaimNames.SessionId, id.ToString()));

        var securityToken = new JwtSecurityToken(
            audience: _configuration["Token:Audience"],
            issuer: _configuration["Token:Issuer"],
            expires: token.Expiration,
            notBefore: DateTime.Now,
            signingCredentials: signingCredentials,
            claims: claims);

        token.RefreshToken = await CreateRefreshTokenAsync();

        var tokenHandler = new JwtSecurityTokenHandler();
        token.AccessToken = tokenHandler.WriteToken(securityToken);

        return token;
    }

    /// <summary>
    /// Rastgele RefreshToken oluşturur.
    /// </summary>
    public Task<string> CreateRefreshTokenAsync()
    {
        var number = new byte[32];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(number);

        return Task.FromResult(Convert.ToBase64String(number));
    }
}
