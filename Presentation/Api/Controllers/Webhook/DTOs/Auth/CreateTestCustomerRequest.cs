namespace Api.Controllers.Webhook.DTOs.Auth;

/// <summary>
/// Test müşterisi oluşturma isteği.
/// </summary>
public record CreateTestCustomerRequest(
    Guid CompanyId,
    Guid UserId);
