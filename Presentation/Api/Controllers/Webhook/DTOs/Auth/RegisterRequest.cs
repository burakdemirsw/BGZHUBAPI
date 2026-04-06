namespace Api.Controllers.Webhook.DTOs.Auth;

public record RegisterRequest(
    string Name,
    string LastName,
    string Email,
    string Password,
    Guid? CompanyId = null);
