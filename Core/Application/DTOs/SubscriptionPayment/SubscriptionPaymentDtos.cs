using System;

namespace Application.DTOs.SubscriptionPayment;

public record SubscriptionPaymentResponse(
    Guid Id,
    Guid CompanyId,
    string? CompanyName,
    Guid? SubscriptionId,
    decimal Amount,
    string Currency,
    string? PaymentMethod,
    DateTime PaymentDate,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string Status,
    string? Description,
    decimal? NetAmount,
    decimal? VatRate);

public record CreateSubscriptionPaymentRequest(
    Guid CompanyId,
    Guid SubscriptionId,
    decimal Amount,
    string Currency,
    string? PaymentMethod,
    DateTime PaymentDate,
    bool IsSuccess,
    string? ErrorMessage);
