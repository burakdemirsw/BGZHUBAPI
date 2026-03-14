using System;

namespace Application.DTOs.Notification;

public record CreateNotificationRequest(
    Guid NotificationTypeId,
    string Title,
    string Message);
