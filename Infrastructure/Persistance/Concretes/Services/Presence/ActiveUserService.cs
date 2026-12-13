#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Presence;
using Application.Repositories;
using Application.Services;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services;

/// <inheritdoc />
public class ActiveUserService : IActiveUserService
{
    /// <summary>Bu süredir hareketi olmayan kullanıcı "boşta" sayılır.</summary>
    private static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(5);

    private readonly IPresenceTracker _presenceTracker;
    private readonly IUserRepository _userRepository;

    public ActiveUserService(IPresenceTracker presenceTracker, IUserRepository userRepository)
    {
        _presenceTracker = presenceTracker;
        _userRepository = userRepository;
    }

    /// <inheritdoc />
    public async Task<List<ActiveUserResponse>> GetListAsync(CancellationToken cancellationToken = default)
    {
        List<UserPresenceInfo> onlineUsers = await _presenceTracker.GetOnlineUsersAsync();
        if (onlineUsers.Count == 0)
            return [];

        List<Guid> userIds = onlineUsers.Select(p => p.UserId).ToList();
        var users = await _userRepository
            .GetWhere(u => userIds.Contains(u.Id), tracking: false)
            .Select(u => new
            {
                u.Id,
                u.Name,
                u.LastName,
                u.Email,
                u.CompanyId,
                CompanyName = u.Company != null ? u.Company.Name : null,
            })
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        DateTime idleBefore = DateTime.UtcNow - IdleAfter;
        return onlineUsers
            .Where(p => users.ContainsKey(p.UserId))
            .OrderByDescending(p => p.LastActivityAt)
            .Select(p =>
            {
                var user = users[p.UserId];
                return new ActiveUserResponse(
                    user.Id,
                    $"{user.Name} {user.LastName}".Trim(),
                    user.Email,
                    user.CompanyId,
                    user.CompanyName,
                    p.ConnectedAt,
                    p.LastActivityAt,
                    p.LastActivityAt < idleBefore,
                    p.ConnectionCount,
                    p.CurrentPage);
            })
            .ToList();
    }
}
