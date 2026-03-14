namespace Application.DTOs.Notification;

public record UpdateNotificationRequest(
    string Title,
    string Message,
    bool IsBlocked);
