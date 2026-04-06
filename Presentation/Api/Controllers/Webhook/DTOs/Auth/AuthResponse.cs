namespace Api.Controllers.Webhook.DTOs.Auth;

/// <summary>
/// Login/Register sonrası dönen kullanıcı ve plan bilgisi.
/// </summary>
public record AuthResponse(
    Guid UserId,
    Guid? CompanyId,
    string AccessToken,
    string RefreshToken,
    DateTime Expiration,
    string Name,
    string Surname,
    DateTime LastLoginDate,
    ActivePlanInfo? ActivePlan = null);

/// <summary>
/// Kullanıcının aktif abonelik planı bilgisi.
/// </summary>
public record ActivePlanInfo(
    Guid PlanId,
    string PlanName,
    string PlanDescription,
    decimal PriceMonthly,
    decimal PriceYearly,
    int MaxMessageCount,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    DateTime SubscriptionStartDate,
    DateTime SubscriptionEndDate,
    int TotalMessageLimit,
    int UsedMessageCount,
    int RemainMessageCount);
