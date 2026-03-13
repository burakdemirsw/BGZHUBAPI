namespace Application.DTOs.User;

public record CreateUserRequest(
    string Name,
    string LastName,
    string Email,
    string Password,
    string Gender);
