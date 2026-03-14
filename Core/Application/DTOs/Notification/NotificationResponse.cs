using System;

namespace Application.DTOs.Notification;

public record NotificationResponse(
    Guid Id,
    Guid NotificationTypeId,
    string Title,
    string Message,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
