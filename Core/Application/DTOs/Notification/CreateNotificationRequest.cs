using System;

namespace Application.DTOs.Notification;

public record CreateNotificationRequest(
    Guid NotificationTypeId,
    Guid UserId,
    string Title,
    string Message);
