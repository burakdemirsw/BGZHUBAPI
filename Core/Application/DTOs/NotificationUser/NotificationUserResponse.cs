using System;

namespace Application.DTOs.NotificationUser;

public record NotificationUserResponse(
    Guid Id,
    Guid NotificationId,
    Guid UserId,
    bool IsRead,
    DateTime? ReadDate,
    DateTime? SentDate,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string NotificationTitle,
    string NotificationMessage);
