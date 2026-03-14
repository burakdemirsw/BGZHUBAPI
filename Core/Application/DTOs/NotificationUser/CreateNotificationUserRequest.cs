using System;

namespace Application.DTOs.NotificationUser;

public record CreateNotificationUserRequest(
    Guid NotificationId,
    Guid UserId);
