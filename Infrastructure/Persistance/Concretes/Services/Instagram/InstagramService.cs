using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Instagram;

// ⚠️ Production'da bu değerleri appsettings + User Secrets veya Environment Variables'a taşıyın.
public class InstagramService
{
    private const string GraphApiAppId = "2082246998779710";
    private const string GraphApiAppSecret = "bea3864eca6f3e4c6fa812a60282c151";
    private const string GraphApiVersion = "v25.0";
    private const string GraphApiConfigId = "500411992500266";
    private const string MetaWebhookVerifyToken = "PlexorinVerifyKlmJ*";
    private const string GraphApiBaseUrl = $"https://graph.facebook.com/{GraphApiVersion}";

    private const string FacebookPageFields =
        "id,name,username,access_token,tasks,picture{url},"
      + "instagram_business_account{id,username,name,profile_picture_url}";

    private const string DefaultWebhookFields = "messages,message_echoes,feed";

    private static readonly string[] RequiredWebhookRoles = ["CREATE_CONTENT", "MANAGE", "MODERATE"];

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
                + $"&code={Uri.EscapeDataString(code)}";

        return await GraphApiGetAsync(url, cancellationToken);
    }

    /// <summary>
    /// Instagram OAuth code ile bağlantı kurar.
    /// AccessToken alır, Facebook sayfalarını ve Instagram Business Account bilgilerini çekerek
    /// UserSocialMediaAccount ve ilgili property'leri oluşturur.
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

        // 2. /me → Facebook app-scoped user ID
        var me = await GetCurrentUserAsync(accessToken, cancellationToken);
        var facebookAppScopedUserId = me.GetProperty("id").GetString();

        // 3. /me/accounts → Facebook sayfaları + Instagram Business Account bilgileri
        var pages = await GetFacebookPagesAsync(accessToken, cancellationToken);

        // 4. Instagram SocialMediaAccount kaydını bul
        var instagramAccount = await _socialMediaAccountRepository
            .GetWhere(a => a.Name == "Instagram" && !a.IsBlocked, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Instagram sosyal medya hesabı tanımı bulunamadı.");

        // 5. UserSocialMediaAccount oluştur
        var now = DateTime.Now;
        var userAccount = new UserSocialMediaAccount
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            UserId = userId,
            SocialMediaAccountId = instagramAccount.Id,
            IsBlocked = false,
            CreatedDate = now,
            UpdatedDate = now
        };

        await _userSocialMediaAccountRepository.AddAsync(userAccount);
        await _userSocialMediaAccountRepository.SaveChangesAsync();

        // 6. Property'leri topla ve toplu kaydet
        var properties = new List<UserSocialMediaAccountProperty>
        {
            CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.AccessToken, accessToken, now),
            CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.FacebookAppScopedUserId, facebookAppScopedUserId, now)
        };

        foreach (var page in pages)
        {
            var pageId = GetStringOrDefault(page, "id");
            var pageName = GetStringOrDefault(page, "name");
            var pageAccessToken = GetStringOrDefault(page, "access_token");

            if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(pageAccessToken))
                continue;

            properties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.FacebookPageId, pageId, now));
            properties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.FacebookPageName, pageName, now));
            properties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.PageAccessToken, pageAccessToken, now));

            // Instagram Business Account varsa property'lerini ekle
            if (page.TryGetProperty("instagram_business_account", out var igAccount)
                && igAccount.ValueKind == JsonValueKind.Object)
            {
                var igId = GetStringOrDefault(igAccount, "id");
                if (!string.IsNullOrEmpty(igId))
                {
                    properties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.InstagramBusinessAccountId, igId, now));
                    properties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.InstagramUsername, GetStringOrDefault(igAccount, "username"), now));
                    properties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.InstagramName, GetStringOrDefault(igAccount, "name"), now));
                    properties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.InstagramProfilePictureUrl, GetStringOrDefault(igAccount, "profile_picture_url"), now));
                }
            }
        }

        await _propertyRepository.AddRangeAsync(properties);
        await _propertyRepository.SaveChangesAsync();

        // 7. Webhook kaydı: yetki varsa sayfaları webhook'a abone et
        var webhookProperties = new List<UserSocialMediaAccountProperty>();

        foreach (var page in pages)
        {
            var pageId = GetStringOrDefault(page, "id");
            var pageAccessToken = GetStringOrDefault(page, "access_token");

            if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(pageAccessToken))
                continue;

            if (!HasWebhookPermission(page))
                continue;

            var subscribed = await RegisterWebhooksAsync(pageId, pageAccessToken, DefaultWebhookFields, cancellationToken);

            webhookProperties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.WebhookSubscribed, subscribed.ToString(), now));
            webhookProperties.Add(CreateProperty(userAccount.Id, SocialMediaAccountPropertyKey.WebhookSubscribedFields, subscribed ? DefaultWebhookFields : string.Empty, now));
        }

        if (webhookProperties.Count > 0)
        {
            await _propertyRepository.AddRangeAsync(webhookProperties);
            await _propertyRepository.SaveChangesAsync();
        }

        return userAccount;
    }

    /// <summary>
    /// Graph API'ye GET isteği atar ve JSON yanıtını döner.
    /// </summary>
    private async Task<JsonElement> GraphApiGetAsync(string url, CancellationToken cancellationToken)
    {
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
    /// Graph API'ye POST isteği atar ve JSON yanıtını döner.
    /// </summary>
    private async Task<JsonElement> GraphApiPostAsync(string url, HttpContent? content, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsync(url, content, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"Meta Graph API POST hatası ({(int)response.StatusCode} {response.StatusCode}): {errorBody}");
        }

        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    /// <summary>
    /// /me endpoint'ini çağırarak Facebook app-scoped kullanıcı bilgilerini getirir.
    /// </summary>
    private async Task<JsonElement> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken)
    {
        var url = $"{GraphApiBaseUrl}/me?access_token={Uri.EscapeDataString(accessToken)}";
        return await GraphApiGetAsync(url, cancellationToken);
    }

    /// <summary>
    /// /me/accounts endpoint'ini çağırarak kullanıcının Facebook sayfalarını
    /// ve bağlı Instagram Business Account bilgilerini getirir.
    /// </summary>
    private async Task<List<JsonElement>> GetFacebookPagesAsync(string accessToken, CancellationToken cancellationToken)
    {
        var pages = new List<JsonElement>();
        var url = $"{GraphApiBaseUrl}/me/accounts"
                + $"?fields={Uri.EscapeDataString(FacebookPageFields)}"
                + $"&access_token={Uri.EscapeDataString(accessToken)}";

        while (!string.IsNullOrEmpty(url))
        {
            var result = await GraphApiGetAsync(url, cancellationToken);

            if (result.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in data.EnumerateArray())
                {
                    pages.Add(item);
                }
            }

            // Pagination: sonraki sayfa varsa devam et
            url = result.TryGetProperty("paging", out var paging)
                  && paging.TryGetProperty("next", out var next)
                  && next.ValueKind == JsonValueKind.String
                ? next.GetString()
                : null;
        }

        return pages;
    }

    /// <summary>
    /// Facebook sayfasını belirtilen webhook alanlarına abone eder.
    /// POST /{pageId}/subscribed_apps?subscribed_fields={fields}&access_token={pageAccessToken}
    /// </summary>
    private async Task<bool> RegisterWebhooksAsync(
        string pageId,
        string pageAccessToken,
        string subscribedFields,
        CancellationToken cancellationToken)
    {
        var url = $"{GraphApiBaseUrl}/{Uri.EscapeDataString(pageId)}/subscribed_apps"
                + $"?subscribed_fields={Uri.EscapeDataString(subscribedFields)}"
                + $"&access_token={Uri.EscapeDataString(pageAccessToken)}";

        try
        {
            var result = await GraphApiPostAsync(url, content: null, cancellationToken);

            // Graph API başarılıysa {"success": true} döner
            return result.TryGetProperty("success", out var success)
                   && success.ValueKind == JsonValueKind.True;
        }
        catch (InvalidOperationException)
        {
            // Webhook kaydı başarısız olursa akışı durdurmadan devam et
            return false;
        }
    }

    /// <summary>
    /// Sayfa tasks alanını kontrol ederek webhook kaydı için gerekli izinleri doğrular.
    /// Gerekli roller: CREATE_CONTENT, MANAGE veya MODERATE + MESSAGING.
    /// </summary>
    private static bool HasWebhookPermission(JsonElement page)
    {
        if (!page.TryGetProperty("tasks", out var tasks) || tasks.ValueKind != JsonValueKind.Array)
            return false;

        var hasMessaging = false;
        var hasRequiredRole = false;

        foreach (var task in tasks.EnumerateArray())
        {
            var taskValue = task.GetString();
            if (string.IsNullOrEmpty(taskValue))
                continue;

            if (string.Equals(taskValue, "MESSAGING", StringComparison.OrdinalIgnoreCase))
                hasMessaging = true;

            foreach (var role in RequiredWebhookRoles)
            {
                if (string.Equals(taskValue, role, StringComparison.OrdinalIgnoreCase))
                {
                    hasRequiredRole = true;
                    break;
                }
            }

            if (hasMessaging && hasRequiredRole)
                return true;
        }

        return hasMessaging && hasRequiredRole;
    }

    /// <summary>
    /// Belirtilen key ve value ile yeni bir UserSocialMediaAccountProperty oluşturur.
    /// </summary>
    private static UserSocialMediaAccountProperty CreateProperty(
        Guid userSocialMediaAccountId,
        SocialMediaAccountPropertyKey key,
        string? value,
        DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        UserSocialMediaAccountId = userSocialMediaAccountId,
        Key = key.ToString(),
        Value = value ?? string.Empty,
        IsBlocked = false,
        CreatedDate = now,
        UpdatedDate = now
    };

    /// <summary>
    /// JsonElement'ten string property'si okur; yoksa boş string döner.
    /// </summary>
    private static string GetStringOrDefault(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString() ?? string.Empty
            : string.Empty;
}
