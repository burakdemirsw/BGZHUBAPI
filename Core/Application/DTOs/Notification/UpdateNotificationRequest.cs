namespace Application.DTOs.Notification;

public record UpdateNotificationRequest(
    bool IsRead,
    bool IsBlocked);
