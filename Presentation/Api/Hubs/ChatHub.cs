using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Application.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Api.Hubs;

/// <summary>
/// Real-time mesajlaşma için SignalR Hub.
/// Kullanıcılar conversation gruplarına katılır ve mesaj bildirimleri alır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
public class ChatHub : Hub
{
    private readonly IUserSocialMediaAccountRepository _userSocialMediaAccountRepository;
    private readonly IConversationRepository _conversationRepository;

    public ChatHub(
        IUserSocialMediaAccountRepository userSocialMediaAccountRepository,
        IConversationRepository conversationRepository)
    {
        _userSocialMediaAccountRepository = userSocialMediaAccountRepository;
        _conversationRepository = conversationRepository;
    }

    /// <summary>
    /// Kullanıcı hub'a bağlandığında, erişimi olan tüm conversation gruplarına otomatik katılır.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (userId == null)
        {
            await base.OnConnectedAsync();
            return;
        }

        // Kullanıcının erişimi olan tüm sosyal medya hesaplarını al
        var socialMediaAccountIds = await _userSocialMediaAccountRepository
            .GetWhere(x => x.UserId == userId.Value && !x.IsBlocked, tracking: false)
            .Select(x => x.SocialMediaAccountId)
            .ToListAsync();

        // Her sosyal medya hesabı için gruba katıl (yeni conversation bildirimleri için)
        foreach (var socialMediaAccountId in socialMediaAccountIds)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"sma_{socialMediaAccountId}");
        }

        // Bu hesaplara ait tüm conversation'ları al
        var conversationIds = await _conversationRepository
            .GetWhere(c => socialMediaAccountIds.Contains(c.SocialMediaAccountId), tracking: false)
            .Select(c => c.Id)
            .ToListAsync();

        // Her conversation için gruba katıl
        foreach (var conversationId in conversationIds)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"conv_{conversationId}");
        }

        // Kullanıcı kendi grubuna da katılır (kişisel bildirimler için)
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId.Value}");

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Belirli bir conversation'a katıl (conversation açıldığında veya yeni conversation geldiğinde).
    /// </summary>
    public async Task JoinConversation(Guid conversationId)
    {
        var userId = GetUserId();
        if (userId == null) return;

        await Groups.AddToGroupAsync(Context.ConnectionId, $"conv_{conversationId}");
    }

    /// <summary>
    /// Conversation'dan ayrıl.
    /// </summary>
    public async Task LeaveConversation(Guid conversationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"conv_{conversationId}");
    }

    /// <summary>
    /// Mesajın okunduğunu bildir.
    /// </summary>
    public async Task MarkAsRead(Guid conversationId, Guid messageId)
    {
        var userId = GetUserId();
        if (userId == null) return;

        // Conversation grubundaki herkese bildir
        await Clients.Group($"conv_{conversationId}")
            .SendAsync("MessageRead", new { ConversationId = conversationId, MessageId = messageId, ReadBy = userId.Value });
    }

    /// <summary>
    /// Yazıyor bildirimi.
    /// </summary>
    public async Task SendTyping(Guid conversationId)
    {
        var userId = GetUserId();
        if (userId == null) return;

        await Clients.OthersInGroup($"conv_{conversationId}")
            .SendAsync("UserTyping", new { ConversationId = conversationId, UserId = userId.Value });
    }

    private Guid? GetUserId()
    {
        var userIdClaim = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                          ?? Context.User?.FindFirst("sub")?.Value;

        if (Guid.TryParse(userIdClaim, out var userId))
            return userId;

        return null;
    }
}
