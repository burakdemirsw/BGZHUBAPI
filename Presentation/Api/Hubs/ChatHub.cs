using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Entities;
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
    private readonly IRepository<UserIntegrationUserSocialMediaAccount> _userIntSmaRepository;
    private readonly IConversationRepository _conversationRepository;

    public ChatHub(
        IRepository<UserIntegrationUserSocialMediaAccount> userIntSmaRepository,
        IConversationRepository conversationRepository)
    {
        _userIntSmaRepository = userIntSmaRepository;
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

        // Kullanıcının erişimi olan tüm UserIntegrationUserSocialMediaAccount Id'lerini al
        var userIntSmaIds = await _userIntSmaRepository
            .GetWhere(x => x.UserId == userId.Value, tracking: false)
            .Select(x => x.Id)
            .ToListAsync();

        // Her UserIntSma için gruba katıl (yeni conversation bildirimleri için)
        foreach (var userIntSmaId in userIntSmaIds)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"uisma_{userIntSmaId}");
        }

        // Bu hesaplara ait tüm conversation'ları al
        var conversationIds = await _conversationRepository
            .GetWhere(c => c.UserIntegrationUserSocialMediaAccountId != null && userIntSmaIds.Contains(c.UserIntegrationUserSocialMediaAccountId.Value), tracking: false)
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
