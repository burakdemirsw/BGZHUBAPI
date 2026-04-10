using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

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
    private readonly IUserIntegrationUserSocialMediaAccountRepository _userIntSmaRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IWebhookService _webhookService;
    private readonly IChatNotificationService _chatNotificationService;
    private readonly ILogger<InstagramService> _logger;

    public InstagramService(
        HttpClient httpClient,
        ISocialMediaAccountRepository socialMediaAccountRepository,
        IUserSocialMediaAccountRepository userSocialMediaAccountRepository,
        IUserSocialMediaAccountPropertyRepository propertyRepository,
        IUserIntegrationUserSocialMediaAccountRepository userIntSmaRepository,
        ICustomerRepository customerRepository,
        IWebhookService webhookService,
        IChatNotificationService chatNotificationService,
        ILogger<InstagramService> logger)
    {
        _httpClient = httpClient;
        _socialMediaAccountRepository = socialMediaAccountRepository;
        _userSocialMediaAccountRepository = userSocialMediaAccountRepository;
        _propertyRepository = propertyRepository;
        _userIntSmaRepository = userIntSmaRepository;
        _customerRepository = customerRepository;
        _webhookService = webhookService;
        _chatNotificationService = chatNotificationService;
        _logger = logger;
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
    /// Gelen Instagram/Facebook webhook payload'ını işler.
    /// entry.id → FacebookPageId eşleşmesi ile hesabı bulur,
    /// sender.id → müşteri eşleşmesi yapar (yoksa Graph API'den username çeker),
    /// mesajları ProcessIncomingMessageAsync ile kaydeder ve SignalR bildirimi gönderir.
    /// </summary>
    public async Task ReceiveWebhookAsync(InstagramWebhookPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (payload.Entry is not { Count: > 0 })
            return;

        foreach (var entry in payload.Entry)
        {
            if (string.IsNullOrEmpty(entry.Id) || entry.Messaging is not { Count: > 0 })
                continue;

            // entry.Id (Facebook Page ID) ile eşleşen property'yi bul
            var pageProperty = await _propertyRepository
                .GetWhere(p => p.Key == nameof(SocialMediaAccountPropertyKey.InstagramBusinessAccountId)
                            && p.Value == entry.Id
                            && !p.IsBlocked, tracking: false)
                .Include(p => p.UserSocialMediaAccount)
                .FirstOrDefaultAsync(cancellationToken);

            if (pageProperty is null)
            {
                _logger.LogWarning("Webhook entry.id={EntryId} ile eşleşen FacebookPageId property bulunamadı.", entry.Id);
                continue;
            }

            var userSmaId = pageProperty.UserSocialMediaAccountId;
            var userSma = pageProperty.UserSocialMediaAccount;

            // PageAccessToken'ı property'lerden al
            var pageAccessToken = await _propertyRepository
                .GetWhere(p => p.UserSocialMediaAccountId == userSmaId
                            && p.Key == nameof(SocialMediaAccountPropertyKey.PageAccessToken)
                            && !p.IsBlocked, tracking: false)
                .Select(p => p.Value)
                .FirstOrDefaultAsync(cancellationToken);

            if (string.IsNullOrEmpty(pageAccessToken))
            {
                _logger.LogWarning("UserSocialMediaAccountId={UserSmaId} için PageAccessToken bulunamadı.", userSmaId);
                continue;
            }

            // UserIntegrationUserSocialMediaAccount kaydını bul
            var userIntSma = await _userIntSmaRepository
                .GetWhere(u => u.UserSocialMediaAccountId == userSmaId, tracking: false)
                .FirstOrDefaultAsync(cancellationToken);

            if (userIntSma is null)
            {
                _logger.LogWarning("UserSocialMediaAccountId={UserSmaId} için UserIntegrationUserSocialMediaAccount bulunamadı.", userSmaId);
                continue;
            }

            foreach (var messaging in entry.Messaging)
            {
                if (messaging.Sender is null || string.IsNullOrEmpty(messaging.Sender.Id))
                    continue;

                // Kendi sayfamızdan gelen echo mesajları atla
                if (string.Equals(messaging.Sender.Id, entry.Id, StringComparison.Ordinal))
                    continue;

                var senderId = messaging.Sender.Id;

                // Müşteri daha önce var mı kontrol et
                var existingCustomer = await _customerRepository
                    .GetWhere(c => c.PlatformAccountId == senderId
                                && c.CompanyId == userSma.CompanyId
                                && c.SocialMediaAccountId == userSma.SocialMediaAccountId,
                              tracking: false)
                    .FirstOrDefaultAsync(cancellationToken);

                string platformUsername;
                string platformName;

                if (existingCustomer is not null)
                {
                    platformUsername = existingCustomer.PlatformUsername;
                    platformName = existingCustomer.PlatformName;
                }
                else
                {
                    // Yeni müşteri - Graph API'den username ve name bilgisini çek
                    (platformUsername, platformName) = await FetchSenderProfileAsync(
                        senderId, pageAccessToken, cancellationToken);
                }

                // Mesaj listesini hazırla
                var messages = new List<IncomingMessageItem>();
                if (messaging.Message is not null && !string.IsNullOrEmpty(messaging.Message.Mid))
                {
                    var mid = messaging.Message.Mid;
                    var attachments = messaging.Message.Attachments;

                    if (attachments is { Count: > 0 })
                    {
                        for (var a = 0; a < attachments.Count; a++)
                        {
                            var att = attachments[a];
                            var attType = att.Type?.ToLowerInvariant();
                            var attUrl = att.Payload?.Url;

                            // İlk attachment'a metin eklenir, diğerlerine eklenmez
                            var text = a == 0 ? messaging.Message.Text : null;
                            // Birden fazla attachment varsa mid'e suffix ekle
                            var platformMsgId = attachments.Count > 1 ? $"{mid}_{a}" : mid;

                            var isStory = string.Equals(attType, "story_mention", StringComparison.Ordinal);

                            messages.Add(new IncomingMessageItem(
                                PlatformMessageId: platformMsgId,
                                MessageText: text,
                                FileUrl: isStory ? null : attUrl,
                                FileType: attType,
                                StoryUrl: isStory ? attUrl : null));
                        }
                    }
                    else
                    {
                        // Sadece metin mesajı
                        messages.Add(new IncomingMessageItem(
                            PlatformMessageId: mid,
                            MessageText: messaging.Message.Text,
                            FileUrl: null,
                            FileType: null,
                            StoryUrl: null));
                    }
                }

                if (messages.Count == 0)
                    continue;

                // ProcessIncomingMessageAsync ile Customer, Conversation, Message oluştur
                var result = await _webhookService.ProcessIncomingMessageAsync(new IncomingMessageRequest(
                    UserIntegrationUserSocialMediaAccountId: userIntSma.Id,
                    SocialMediaAccountId: userSma.SocialMediaAccountId,
                    CompanyId: userSma.CompanyId,
                    CustomerPlatformAccountId: senderId,
                    CustomerPlatformUsername: platformUsername,
                    CustomerPlatformName: platformName,
                    FirstName: null,
                    LastName: null,
                    Description: null,
                    LangCode: "tr",
                    Messages: messages,
                    Contacts: null,
                    Address: null,
                    UserId: userSma.UserId
                ));

                // Yeni conversation ise ÖNCE conversation bildirimi gönder
                // (client bu bildirimi alıp conv grubuna katılabilsin)
                if (result.IsNewConversation)
                {
                    try
                    {
                        await _chatNotificationService.NotifyNewConversationAsync(
                            userIntSma.Id,
                            new NewConversationNotification(
                                result.ConversationId,
                                userIntSma.Id,
                                platformName,
                                platformUsername,
                                result.CreatedDate));
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "NewConversation bildirimi gönderilemedi. ConversationId={ConversationId}", result.ConversationId);
                    }
                }

                // SignalR ile mesaj bildirimi gönder
                for (var i = 0; i < result.MessageIds.Count; i++)
                {
                    var messageId = result.MessageIds[i];
                    var msgItem = messages[i];

                    var notification = new ChatMessageNotification(
                        messageId,
                        result.ConversationId,
                        msgItem.MessageText,
                        msgItem.FileUrl,
                        "customer",
                        false,
                        result.CreatedDate);

                    try
                    {
                        // Yeni conversation: client henüz conv grubuna katılmamış olabilir,
                        // user grubuna doğrudan gönder
                        if (result.IsNewConversation)
                        {
                            await _chatNotificationService.NotifyUserAsync(
                                userSma.UserId,
                                "NewMessage",
                                notification);
                        }
                        else
                        {
                            await _chatNotificationService.NotifyNewMessageAsync(
                                result.ConversationId,
                                notification);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Mesaj bildirimi gönderilemedi. MessageId={MessageId}, ConversationId={ConversationId}", messageId, result.ConversationId);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Graph API'den sender profil bilgilerini (username, name) çeker.
    /// Hata durumunda sender ID'yi fallback olarak kullanır.
    /// </summary>
    private async Task<(string Username, string Name)> FetchSenderProfileAsync(
        string senderId,
        string pageAccessToken,
        CancellationToken cancellationToken)
    {
        try
        {
            var url = $"{GraphApiBaseUrl}/{Uri.EscapeDataString(senderId)}"
                    + $"?fields=name,username"
                    + $"&access_token={Uri.EscapeDataString(pageAccessToken)}";

            var profile = await GraphApiGetAsync(url, cancellationToken);

            var username = profile.TryGetProperty("username", out var usernameProp)
                           && usernameProp.ValueKind == JsonValueKind.String
                ? usernameProp.GetString() ?? senderId
                : senderId;

            var name = profile.TryGetProperty("name", out var nameProp)
                       && nameProp.ValueKind == JsonValueKind.String
                ? nameProp.GetString() ?? username
                : username;

            return (username, name);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Sender profili alınamadı. SenderId={SenderId}", senderId);
            return (senderId, senderId);
        }
    }

    /// <summary>
    /// JsonElement'ten string property'si okur; yoksa boş string döner.
    /// </summary>
    private static string GetStringOrDefault(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString() ?? string.Empty
            : string.Empty;
}
