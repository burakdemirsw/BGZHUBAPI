using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Application.DTOs.Presence;
using Application.Repositories;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Api.Hubs;

/// <summary>
/// Şirket bazında kullanıcı presence (aktiflik) durumunu yöneten SignalR Hub
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
public class PresenceHub : Hub
{
    /// <summary>Kullanıcının bildirim listesine (zil simgesi) yeni kayıt eklendi; içerik gönderilmez.</summary>
    public const string NotificationReceivedEvent = "NotificationReceived";

    /// <summary>Hesaba yeni giriş yapıldı; yeni oturumun kimliğini taşır. Oturumu farklı olan sayfa giriş ekranına döner.</summary>
    public const string SessionStartedEvent = "SessionStarted";

    /// <summary>Şifre değişti, hesap bütün cihazlarda kapandı; açık sayfalar giriş ekranına döner.</summary>
    public const string SessionsClosedEvent = "SessionsClosed";

    private const int MaxPageLength = 100;

    private readonly IPresenceTracker _presenceTracker;
    private readonly IUserRepository _userRepository;

    public PresenceHub(IPresenceTracker presenceTracker, IUserRepository userRepository)
    {
        _presenceTracker = presenceTracker;
        _userRepository = userRepository;
    }

    /// <summary>Konuşma bazlı bildirim grubu adı.</summary>
    public static string ConversationGroup(Guid conversationId) => $"conversation_{conversationId}";

    /// <summary>Kullanıcı bazlı bildirim grubu adı.</summary>
    public static string UserGroup(Guid userId) => $"user_{userId}";

    /// <summary>Sosyal medya hesabı bazlı bildirim grubu adı.</summary>
    public static string SocialMediaAccountGroup(Guid userIntSmaId) => $"sma_{userIntSmaId}";

    /// <summary>
    /// Client, açık olan konuşmanın AI yanıtlarını almak için gruba katılır.
    /// </summary>
    public Task JoinConversation(Guid conversationId)
        => Groups.AddToGroupAsync(Context.ConnectionId, ConversationGroup(conversationId));

    /// <summary>
    /// Client, konuşmayı kapattığında gruptan ayrılır.
    /// </summary>
    public Task LeaveConversation(Guid conversationId)
        => Groups.RemoveFromGroupAsync(Context.ConnectionId, ConversationGroup(conversationId));

    /// <summary>
    /// Client, kullanıcı paneli kullandıkça (tıklama, yazma) en çok dakikada bir çağırır; Aktif Kullanıcılar ekranındaki
    /// son hareket buradan gelir.
    /// </summary>
    public Task ReportActivity()
        => GetUserId() is { } userId ? _presenceTracker.RecordActivityAsync(userId, Context.ConnectionId) : Task.CompletedTask;

    /// <summary>
    /// Client, ekran değiştikçe ve yeniden bağlanınca açık ekranın adını bildirir (Aktif Kullanıcılar). Yalnız ekran adı
    /// gelir; adres ve kayıt bilgisi gönderilmez.
    /// </summary>
    public Task ReportPage(string? page)
    {
        if (GetUserId() is not { } userId)
            return Task.CompletedTask;

        var name = page?.Trim();
        if (string.IsNullOrEmpty(name))
            name = null;
        else if (name.Length > MaxPageLength)
            name = name[..MaxPageLength];
        return _presenceTracker.SetCurrentPageAsync(userId, Context.ConnectionId, name);
    }

    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (userId == null)
        {
            await base.OnConnectedAsync();
            return;
        }

        // Kullanıcı bilgilerini al
        var user = await _userRepository
            .GetWhere(u => u.Id == userId.Value, tracking: false)
            .FirstOrDefaultAsync();

        if (user == null)
        {
            await base.OnConnectedAsync();
            return;
        }

        var companyId = user.CompanyId;
        var userInfo = new OnlineUserDto(
            UserId: user.Id,
            Name: user.Name,
            LastName: user.LastName,
            Initials: GetInitials(user.Name, user.LastName),
            AvatarColor: GetAvatarColor($"{user.Name} {user.LastName}"),
            ConnectedAt: DateTime.Now
        );

        // Şirket (varsa) ve kullanıcı gruplarına katıl
        if (companyId.HasValue)
            await Groups.AddToGroupAsync(Context.ConnectionId, $"company_{companyId}");
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId.Value));

        // Presence tracker'a ekle
        var isNewConnection = await _presenceTracker.UserConnectedAsync(
            userId.Value,
            companyId,
            Context.ConnectionId,
            userInfo
        );

        // Eğer yeni bağlantı ise (ilk tab), şirketteki herkese bildir
        if (isNewConnection && companyId.HasValue)
        {
            var statusDto = new UserConnectionStatusDto(
                UserId: user.Id,
                Name: user.Name,
                LastName: user.LastName,
                Initials: userInfo.Initials,
                AvatarColor: userInfo.AvatarColor,
                IsOnline: true,
                Timestamp: DateTime.Now
            );

            await Clients.Group($"company_{companyId}")
                .SendAsync("UserConnected", statusDto);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        if (userId == null)
        {
            await base.OnDisconnectedAsync(exception);
            return;
        }

        var companyId = await _presenceTracker.GetUserCompanyIdAsync(userId.Value);

        // Presence tracker'dan çıkar
        var isOffline = await _presenceTracker.UserDisconnectedAsync(userId.Value, Context.ConnectionId);

        // Eğer tamamen offline olduysa (tüm tab'lar kapatıldı), şirketteki herkese bildir
        if (isOffline && companyId.HasValue)
        {
            var user = await _userRepository
                .GetWhere(u => u.Id == userId.Value, tracking: false)
                .FirstOrDefaultAsync();

            if (user != null)
            {
                var statusDto = new UserConnectionStatusDto(
                    UserId: user.Id,
                    Name: user.Name,
                    LastName: user.LastName,
                    Initials: GetInitials(user.Name, user.LastName),
                    AvatarColor: GetAvatarColor($"{user.Name} {user.LastName}"),
                    IsOnline: false,
                    Timestamp: DateTime.Now
                );

                await Clients.Group($"company_{companyId.Value}")
                    .SendAsync("UserDisconnected", statusDto);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Şirketteki aktif kullanıcıları getirir
    /// </summary>
    public async Task<CompanyPresenceResponse> GetOnlineTeamMembers()
    {
        var userId = GetUserId();
        if (userId == null)
            return new CompanyPresenceResponse(Guid.Empty, []);

        var companyId = await _presenceTracker.GetUserCompanyIdAsync(userId.Value);
        if (!companyId.HasValue)
        {
            // Kullanıcı henüz tracker'da değilse DB'den al
            var user = await _userRepository
                .GetWhere(u => u.Id == userId.Value, tracking: false)
                .FirstOrDefaultAsync();

            if (user?.CompanyId == null)
                return new CompanyPresenceResponse(Guid.Empty, []);

            companyId = user.CompanyId;
        }

        var onlineUsers = await _presenceTracker.GetOnlineUsersForCompanyAsync(companyId.Value);

        // Kendini listeden çıkar
        onlineUsers = onlineUsers.Where(u => u.UserId != userId.Value).ToList();

        return new CompanyPresenceResponse(companyId.Value, onlineUsers);
    }

    private Guid? GetUserId()
    {
        var userIdClaim = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                          ?? Context.User?.FindFirst("sub")?.Value;

        if (Guid.TryParse(userIdClaim, out var userId))
            return userId;

        return null;
    }

    private static string GetInitials(string name, string lastName)
    {
        var firstInitial = !string.IsNullOrEmpty(name) ? name[0].ToString().ToUpper() : "";
        var lastInitial = !string.IsNullOrEmpty(lastName) ? lastName[0].ToString().ToUpper() : "";
        return $"{firstInitial}{lastInitial}";
    }

    private static string GetAvatarColor(string name)
    {
        var colors = new[]
        {
            "#FF6B6B", "#4ECDC4", "#45B7D1", "#96CEB4", "#FFEAA7",
            "#DDA0DD", "#98D8C8", "#F7DC6F", "#BB8FCE", "#85C1E9"
        };

        var hash = name.GetHashCode();
        return colors[Math.Abs(hash) % colors.Length];
    }
}
