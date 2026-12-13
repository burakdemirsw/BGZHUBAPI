using System;
using System.Collections.Generic;

namespace Application.DTOs.Presence;

/// <summary>
/// Aktif kullanıcı bilgisi (Takım Arkadaşları listesi için)
/// </summary>
public record OnlineUserDto(
    Guid UserId,
    string Name,
    string LastName,
    string Initials,
    string AvatarColor,
    DateTime ConnectedAt);

/// <summary>
/// Kullanıcı bağlantı durumu değişikliği
/// </summary>
public record UserConnectionStatusDto(
    Guid UserId,
    string Name,
    string LastName,
    string Initials,
    string AvatarColor,
    bool IsOnline,
    DateTime Timestamp);

/// <summary>
/// Şirketteki tüm aktif kullanıcıların listesi
/// </summary>
public record CompanyPresenceResponse(
    Guid CompanyId,
    List<OnlineUserDto> OnlineUsers);

/// <summary>
/// Bağlı bir kullanıcının oturum bilgisi (sunucunun belleğinden). Tarihler UTC.
/// </summary>
public record UserPresenceInfo(
    Guid UserId,
    DateTime ConnectedAt,
    DateTime LastActivityAt,
    int ConnectionCount,
    string? CurrentPage);

/// <summary>
/// Aktif Kullanıcılar ekranının satırı: paneli şu anda açık olan kullanıcı. Tarihler UTC.
/// </summary>
/// <param name="ConnectedAt">Paneli açtığı an; sayfa yenilemede değişmez</param>
/// <param name="LastActivityAt">Son tıklama / yazma anı (istemci en çok dakikada bir bildirir)</param>
/// <param name="IsIdle">Panel açık ama bir süredir kullanılmıyor</param>
/// <param name="ConnectionCount">Açık sekme / cihaz sayısı</param>
/// <param name="CurrentPage">Bulunduğu ekranın adı (birden çok sekmede en son kullanılanınki); bilinmiyorsa boş</param>
public record ActiveUserResponse(
    Guid UserId,
    string FullName,
    string Email,
    Guid? CompanyId,
    string? CompanyName,
    DateTime ConnectedAt,
    DateTime LastActivityAt,
    bool IsIdle,
    int ConnectionCount,
    string? CurrentPage);
