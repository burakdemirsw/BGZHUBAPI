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

// ══════════════════════════════════════
//  CONVERSATION
// ══════════════════════════════════════

public record ConversationResponse(
    Guid Id,
    Guid SocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId,
    string? CustomerName,
    DateTime? LastMessageDate,
    bool IsFavorite,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationRequest(
    Guid SocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId);

public record UpdateConversationRequest(
    Guid SocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId,
    DateTime? LastMessageDate,
    bool IsFavorite,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked);
