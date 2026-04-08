namespace Application.DTOs.User;

public record UpdateUserRequest(
    string Name,
    string LastName,
    string Gender,
    bool IsBlocked,
    string? PhotoUrl = null,
    string? PhoneNumber = null);
