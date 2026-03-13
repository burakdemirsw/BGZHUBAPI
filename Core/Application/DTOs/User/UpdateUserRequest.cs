namespace Application.DTOs.User;

public record UpdateUserRequest(
    string Name,
    string LastName,
    string Email,
    string Gender,
    bool IsBlocked);
