namespace Api.DTOs.Auth;

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime Expiration,
    string Name,
    string Surname,
    DateTime LastLoginDate);
