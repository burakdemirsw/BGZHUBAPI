namespace Api.Controllers.Webhook.DTOs.Auth;

/// <summary>
/// Test hesabı oluşturma yanıtı. E-posta ve şifreyi de içerir.
/// </summary>
public record TestAccountResponse(
    Guid UserId,
    Guid? CompanyId,
    string Email,
    string Password,
    string AccessToken,
    string RefreshToken,
    DateTime Expiration,
    string Name,
    string Surname,
    DateTime LastLoginDate);
