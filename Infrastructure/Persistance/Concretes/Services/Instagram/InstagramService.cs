using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Instagram;

// ⚠️ Production'da bu değerleri appsettings + User Secrets veya Environment Variables'a taşıyın.
public class InstagramService
{
    private const string GraphApiAppId = "2082246998779710";
    private const string GraphApiAppSecret = "bea3864eca6f3e4c6fa812a60282c151";
    private const string GraphApiVersion = "v25.0";
    private const string GraphApiConfigId = "500411992500266";
    private const string GraphApiCallbackUrl = "https://investment-merchant-api.com/api/instagram/webhook";
    private const string MetaWebhookVerifyToken = "PlexorinVerifyKlmJ*";
    private const string GraphApiBaseUrl = $"https://graph.facebook.com/{GraphApiVersion}";

    /// <summary>
    /// Webhook verify token doğrulaması yapar.
    /// </summary>
    public static bool VerifyWebhookToken(string token) =>
        string.Equals(token, MetaWebhookVerifyToken, StringComparison.Ordinal);

    private readonly HttpClient _httpClient;
    private readonly ISocialMediaAccountRepository _socialMediaAccountRepository;
    private readonly IUserSocialMediaAccountRepository _userSocialMediaAccountRepository;
    private readonly IUserSocialMediaAccountPropertyRepository _propertyRepository;

    public InstagramService(
        HttpClient httpClient,
        ISocialMediaAccountRepository socialMediaAccountRepository,
        IUserSocialMediaAccountRepository userSocialMediaAccountRepository,
        IUserSocialMediaAccountPropertyRepository propertyRepository)
    {
        _httpClient = httpClient;
        _socialMediaAccountRepository = socialMediaAccountRepository;
        _userSocialMediaAccountRepository = userSocialMediaAccountRepository;
        _propertyRepository = propertyRepository;
    }

    /// <summary>
    /// OAuth authorization code'u access token ile değiştirir.
    /// </summary>
    public async Task<JsonElement> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        var url = $"{GraphApiBaseUrl}/oauth/access_token"
                + $"?client_id={GraphApiAppId}"
                + $"&client_secret={GraphApiAppSecret}"
                + $"&redirect_uri={Uri.EscapeDataString(GraphApiCallbackUrl)}"
                + $"&code={Uri.EscapeDataString(code)}";

        using var response = await _httpClient.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"Meta Graph API hatası ({(int)response.StatusCode} {response.StatusCode}): {errorBody}");
        }

        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    /// <summary>
    /// Instagram OAuth code ile bağlantı kurar.
    /// AccessToken alır, UserSocialMediaAccount ve AccessToken property'si oluşturur.
    /// </summary>
    public async Task<UserSocialMediaAccount> ConnectInstagramAsync(
        Guid companyId,
        Guid userId,
        string code,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        // 1. Code → AccessToken
        var tokenResponse = await ExchangeCodeAsync(code, cancellationToken);

        if (!tokenResponse.TryGetProperty("access_token", out var accessTokenElement))
        {
            throw new InvalidOperationException("Meta Graph API yanıtında access_token bulunamadı.");
        }

        var accessToken = accessTokenElement.GetString()
            ?? throw new InvalidOperationException("access_token değeri boş.");

        // 2. Instagram SocialMediaAccount kaydını bul
        var instagramAccount = await _socialMediaAccountRepository
            .GetWhere(a => a.Name == "Instagram" && !a.IsBlocked, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Instagram sosyal medya hesabı tanımı bulunamadı.");

        // 3. UserSocialMediaAccount oluştur
        var userAccount = new UserSocialMediaAccount
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            UserId = userId,
            SocialMediaAccountId = instagramAccount.Id,
            IsBlocked = false,
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _userSocialMediaAccountRepository.AddAsync(userAccount);
        await _userSocialMediaAccountRepository.SaveChangesAsync();

        // 4. AccessToken property'si oluştur
        var tokenProperty = new UserSocialMediaAccountProperty
        {
            Id = Guid.NewGuid(),
            UserSocialMediaAccountId = userAccount.Id,
            Key = "AccessToken",
            Value = accessToken,
            IsBlocked = false,
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _propertyRepository.AddAsync(tokenProperty);
        await _propertyRepository.SaveChangesAsync();

        return userAccount;
    }
}
