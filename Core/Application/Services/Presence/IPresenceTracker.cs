using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Presence;

namespace Application.Services;

/// <summary>
/// Aktif kullanıcıları takip eden servis interface'i
/// </summary>
public interface IPresenceTracker
{
    /// <summary>
    /// Kullanıcı bağlandığında çağrılır; ilk bağlantısıysa true döner. Şirketi olmayan kullanıcıda companyId boştur.
    /// </summary>
    Task<bool> UserConnectedAsync(Guid userId, Guid? companyId, string connectionId, OnlineUserDto userInfo);

    /// <summary>
    /// Kullanıcı ayrıldığında çağrılır
    /// </summary>
    Task<bool> UserDisconnectedAsync(Guid userId, string connectionId);

    /// <summary>
    /// Kullanıcı paneli kullandığında (tıklama, yazma) çağrılır; son hareket zamanını günceller
    /// </summary>
    Task RecordActivityAsync(Guid userId, string connectionId);

    /// <summary>
    /// Kullanıcının o sekmede açtığı ekranın adı. Son hareket zamanını değiştirmez (yeniden bağlanınca da gönderilir).
    /// </summary>
    Task SetCurrentPageAsync(Guid userId, string connectionId, string? page);

    /// <summary>
    /// Bütün şirketlerde şu anda bağlı olan kullanıcılar
    /// </summary>
    Task<List<UserPresenceInfo>> GetOnlineUsersAsync();

    /// <summary>
    /// Belirli bir şirketteki aktif kullanıcıları getirir
    /// </summary>
    Task<List<OnlineUserDto>> GetOnlineUsersForCompanyAsync(Guid companyId);

    /// <summary>
    /// Kullanıcının aktif olup olmadığını kontrol eder
    /// </summary>
    Task<bool> IsUserOnlineAsync(Guid userId);

    /// <summary>
    /// Kullanıcının şirket ID'sini getirir
    /// </summary>
    Task<Guid?> GetUserCompanyIdAsync(Guid userId);

    /// <summary>
    /// Kullanıcının tüm bağlantı ID'lerini getirir
    /// </summary>
    Task<List<string>> GetConnectionsForUserAsync(Guid userId);
}
