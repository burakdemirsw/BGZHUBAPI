namespace Api.DTOs.Auth;

public record AuthResponse(
    Guid UserId,
    string AccessToken,
    string RefreshToken,
    DateTime Expiration,
    string Name,
    string Surname,
    DateTime LastLoginDate);
