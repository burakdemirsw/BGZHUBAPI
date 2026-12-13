#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Presence;
using Application.Services;

namespace Persistance.Concretes.Services;

/// <summary>
/// In-memory presence tracker implementation (singleton). API yeniden başlayınca sıfırlanır; istemciler kendiliğinden
/// yeniden bağlanır. Ölçeklendirme için Redis'e geçilebilir.
/// </summary>
public class PresenceTracker : IPresenceTracker
{
    /// <summary>
    /// Sayfa yenileme ve kısa bağlantı kopmaları yeni oturum sayılmaz: kullanıcı bu süre içinde dönerse bağlanma ve son
    /// hareket zamanı korunur.
    /// </summary>
    private static readonly TimeSpan ReconnectGrace = TimeSpan.FromMinutes(1);

    // Bağlan / ayrıl aynı anda gelebilir (sayfa yenileme); bağlantı sayısı ve kayıt birlikte, tek kilitle değişir
    private readonly object _lock = new();

    // Ayrılan kullanıcının kaydı bağlantısız kalır (ReconnectGrace için); kullanıcı başına tek kayıttır
    private readonly Dictionary<Guid, UserPresence> _users = [];

    private sealed class UserPresence
    {
        public HashSet<string> ConnectionIds { get; } = [];
        public Guid? CompanyId { get; set; }
        public required OnlineUserDto UserInfo { get; set; }
        public DateTime ConnectedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public DateTime DisconnectedAt { get; set; }

        public bool IsOnline => ConnectionIds.Count > 0;
    }

    public Task<bool> UserConnectedAsync(Guid userId, Guid? companyId, string connectionId, OnlineUserDto userInfo)
    {
        var now = DateTime.UtcNow;
        lock (_lock)
        {
            if (!_users.TryGetValue(userId, out var presence))
            {
                presence = new UserPresence { UserInfo = userInfo };
                _users[userId] = presence;
            }

            var isFirstConnection = !presence.IsOnline;
            if (isFirstConnection && now - presence.DisconnectedAt > ReconnectGrace)
            {
                presence.ConnectedAt = now;
                presence.LastActivityAt = now;
            }

            presence.CompanyId = companyId;
            presence.UserInfo = userInfo;
            presence.ConnectionIds.Add(connectionId);
            return Task.FromResult(isFirstConnection);
        }
    }

    public Task<bool> UserDisconnectedAsync(Guid userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_users.TryGetValue(userId, out var presence) || !presence.ConnectionIds.Remove(connectionId))
                return Task.FromResult(false);

            if (presence.IsOnline)
                return Task.FromResult(false); // Hala diğer tab'larda aktif

            presence.DisconnectedAt = DateTime.UtcNow;
            return Task.FromResult(true); // Kullanıcı tamamen offline
        }
    }

    public Task RecordActivityAsync(Guid userId)
    {
        lock (_lock)
        {
            if (_users.TryGetValue(userId, out var presence))
                presence.LastActivityAt = DateTime.UtcNow;
        }
        return Task.CompletedTask;
    }

    public Task<List<UserPresenceInfo>> GetOnlineUsersAsync()
    {
        lock (_lock)
        {
            return Task.FromResult(_users
                .Where(u => u.Value.IsOnline)
                .Select(u => new UserPresenceInfo(
                    u.Key, u.Value.ConnectedAt, u.Value.LastActivityAt, u.Value.ConnectionIds.Count))
                .ToList());
        }
    }

    public Task<List<OnlineUserDto>> GetOnlineUsersForCompanyAsync(Guid companyId)
    {
        lock (_lock)
        {
            return Task.FromResult(_users.Values
                .Where(p => p.IsOnline && p.CompanyId == companyId)
                .Select(p => p.UserInfo)
                .ToList());
        }
    }

    public Task<bool> IsUserOnlineAsync(Guid userId)
    {
        lock (_lock)
            return Task.FromResult(_users.TryGetValue(userId, out var presence) && presence.IsOnline);
    }

    public Task<Guid?> GetUserCompanyIdAsync(Guid userId)
    {
        lock (_lock)
            return Task.FromResult(_users.TryGetValue(userId, out var presence) && presence.IsOnline ? presence.CompanyId : null);
    }

    public Task<List<string>> GetConnectionsForUserAsync(Guid userId)
    {
        lock (_lock)
            return Task.FromResult(_users.TryGetValue(userId, out var presence) ? presence.ConnectionIds.ToList() : []);
    }
}
