using System;

namespace Application.DTOs.Notification;

public record NotificationResponse(
    Guid Id,
    Guid NotificationTypeId,
    Guid UserId,
    string Title,
    string Message,
    bool IsRead,
    bool IsBlocked,
    DateTime? SentDate,
    DateTime? ReadDate,
    DateTime CreatedDate,
    DateTime UpdatedDate);
