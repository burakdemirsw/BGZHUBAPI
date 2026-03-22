using System;

namespace Application.DTOs.Customer;

// ══════════════════════════════════════
//  CUSTOMER
// ══════════════════════════════════════

public record CustomerResponse(
    Guid Id,
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerRequest(
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName);

public record UpdateCustomerRequest(
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked);

/// <summary>
/// Müşteri filtreleme parametreleri.
/// </summary>
public record CustomerFilterRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? PlatformName = null,
    byte? Status = null,
    bool? IsBlocked = null,
    Guid? UserId = null,
    Guid? SocialMediaAccountId = null,
    string? SortBy = null,
    bool SortDescending = false);

/// <summary>
/// İlişkili verilerle birlikte müşteri detay response'u.
/// </summary>
public record CustomerDetailResponse(
    Guid Id,
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    UserSummary? User,
    SocialMediaAccountSummary? SocialMediaAccount,
    CompanySummary? Company);

public record UserSummary(
    Guid Id,
    string? FirstName,
    string? LastName,
    string? Email);

public record SocialMediaAccountSummary(
    Guid Id,
    string? AccountName,
    string? Platform);

public record CompanySummary(
    Guid Id,
    string? Name);

// ══════════════════════════════════════
//  CONVERSATION
// ══════════════════════════════════════

public record ConversationResponse(
    Guid Id,
    Guid? UserIntegrationUserSocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId,
    string? CustomerName,
    DateTime? LastMessageDate,
    bool IsFavorite,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked,
    bool IsEscalateToHuman,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationRequest(
    Guid? UserIntegrationUserSocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId);

public record UpdateConversationRequest(
    Guid? UserIntegrationUserSocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId,
    DateTime? LastMessageDate,
    bool IsFavorite,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked,
    bool IsEscalateToHuman);


