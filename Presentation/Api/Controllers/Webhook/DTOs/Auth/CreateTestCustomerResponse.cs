namespace Api.Controllers.Webhook.DTOs.Auth;

/// <summary>
/// Test müşterisi oluşturma yanıtı.
/// </summary>
public record CreateTestCustomerResponse(
    Guid CustomerId,
    Guid CompanyId,
    Guid UserId,
    Guid SocialMediaAccountId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    string FirstName,
    string LastName,
    string Description,
    DateTime CreatedDate);
