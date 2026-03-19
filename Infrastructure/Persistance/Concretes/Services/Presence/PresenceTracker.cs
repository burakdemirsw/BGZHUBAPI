using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Presence;
using Application.Services;

namespace Persistance.Concretes.Services;

/// <summary>
/// In-memory presence tracker implementation.
/// Ölçeklendirme için Redis'e geçilebilir.
/// </summary>
public class PresenceTracker : IPresenceTracker
{
    // userId -> (connectionIds, companyId, userInfo)
    private static readonly ConcurrentDictionary<Guid, UserPresence> _onlineUsers = new();

    // companyId -> userIds (hızlı şirket bazlı erişim için)
    private static readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, byte>> _companyUsers = new();

    private class UserPresence
    {
        public ConcurrentDictionary<string, byte> ConnectionIds { get; } = new();
        public Guid CompanyId { get; set; }
        public OnlineUserDto UserInfo { get; set; } = null!;
    }

    public Task<bool> UserConnectedAsync(Guid userId, Guid companyId, string connectionId, OnlineUserDto userInfo)
    {
        var isNewUser = false;

        var presence = _onlineUsers.GetOrAdd(userId, _ =>
        {
            isNewUser = true;
            return new UserPresence
            {
                CompanyId = companyId,
                UserInfo = userInfo
            };
        });

        presence.ConnectionIds.TryAdd(connectionId, 0);

        // Şirket kullanıcı listesine ekle
        var companyUserList = _companyUsers.GetOrAdd(companyId, _ => new ConcurrentDictionary<Guid, byte>());
        companyUserList.TryAdd(userId, 0);

        return Task.FromResult(isNewUser);
    }

    public Task<bool> UserDisconnectedAsync(Guid userId, string connectionId)
    {
        if (!_onlineUsers.TryGetValue(userId, out var presence))
            return Task.FromResult(false);

        presence.ConnectionIds.TryRemove(connectionId, out _);

        // Tüm bağlantılar kapatıldıysa kullanıcıyı çıkar
        if (presence.ConnectionIds.IsEmpty)
        {
            _onlineUsers.TryRemove(userId, out _);

            // Şirket listesinden çıkar
            if (_companyUsers.TryGetValue(presence.CompanyId, out var companyUserList))
            {
                companyUserList.TryRemove(userId, out _);
            }

            return Task.FromResult(true); // Kullanıcı tamamen offline
        }

        return Task.FromResult(false); // Hala diğer tab'larda aktif
    }

    public Task<List<OnlineUserDto>> GetOnlineUsersForCompanyAsync(Guid companyId)
    {
        var result = new List<OnlineUserDto>();

        if (_companyUsers.TryGetValue(companyId, out var companyUserList))
        {
            foreach (var userId in companyUserList.Keys)
            {
                if (_onlineUsers.TryGetValue(userId, out var presence))
                {
                    result.Add(presence.UserInfo);
                }
            }
        }

        return Task.FromResult(result);
    }

    public Task<bool> IsUserOnlineAsync(Guid userId)
    {
        return Task.FromResult(_onlineUsers.ContainsKey(userId));
    }

    public Task<Guid?> GetUserCompanyIdAsync(Guid userId)
    {
        if (_onlineUsers.TryGetValue(userId, out var presence))
        {
            return Task.FromResult<Guid?>(presence.CompanyId);
        }
        return Task.FromResult<Guid?>(null);
    }

    public Task<List<string>> GetConnectionsForUserAsync(Guid userId)
    {
        if (_onlineUsers.TryGetValue(userId, out var presence))
        {
            return Task.FromResult(presence.ConnectionIds.Keys.ToList());
        }
        return Task.FromResult(new List<string>());
    }
}
