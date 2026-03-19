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
