using System;
using System.Collections.Generic;

namespace Application.DTOs.Order
{
    // ══════════════════════════════════════════════════════════════════════════════
    // ORDER STATUS DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record OrderStatusDto(
        Guid Id,
        string Name,
        string? Description,
        bool IsBlocked);

    public record CreateOrderStatusRequest(
        string Name,
        string? Description);

    public record UpdateOrderStatusRequest(
        string Name,
        string? Description,
        bool IsBlocked);

    // ══════════════════════════════════════════════════════════════════════════════
    // PAYMENT TYPE DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record PaymentTypeDto(
        Guid Id,
        string Name,
        string? Description,
        bool IsBlocked);

    public record CreatePaymentTypeRequest(
        string Name,
        string? Description);

    public record UpdatePaymentTypeRequest(
        string Name,
        string? Description,
        bool IsBlocked);

    // ══════════════════════════════════════════════════════════════════════════════
    // PAYMENT STATUS DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record PaymentStatusDto(
        Guid Id,
        string Name,
        string? Description,
        bool IsBlocked);

    public record CreatePaymentStatusRequest(
        string Name,
        string? Description);

    public record UpdatePaymentStatusRequest(
        string Name,
        string? Description,
        bool IsBlocked);

    // ══════════════════════════════════════════════════════════════════════════════
    // ORDER DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record OrderDto(
        Guid Id,
        Guid IntegrationId,
        Guid CompanyId,
        Guid UserId,
        Guid CustomerId,
        string? CustomerName,
        Guid OrderStatusId,
        string? OrderStatusName,
        Guid? PaymentTypeId,
        string? PaymentTypeName,
        Guid? AddressId,
        string? IntegrationOrderNo,
        string? IntegrationOrderId,
        DateOnly OrderDate,
        TimeOnly OrderTime,
        string? Description,
        string CurrencyCode,
        bool IsCompleted,
        bool IsCancel,
        bool IsCreatedByAgent,
        List<OrderItemDto>? Items);

    public record OrderListDto(
        Guid Id,
        string? IntegrationOrderNo,
        string? CustomerName,
        string? OrderStatusName,
        string CurrencyCode,
        bool IsCompleted,
        bool IsCancel,
        DateOnly OrderDate,
        int ItemCount);

    public record CreateOrderRequest(
        Guid IntegrationId,
        Guid CompanyId,
        Guid UserId,
        Guid CustomerId,
        Guid OrderStatusId,
        Guid? PaymentTypeId,
        Guid? AddressId,
        string? IntegrationOrderNo,
        string? IntegrationOrderId,
        DateOnly OrderDate,
        TimeOnly OrderTime,
        string? Description,
        string CurrencyCode = "TRY",
        bool IsCreatedByAgent = false,
        List<CreateOrderItemRequest>? Items = null);

    public record UpdateOrderRequest(
        Guid OrderStatusId,
        Guid? PaymentTypeId,
        Guid? AddressId,
        string? Description,
        bool IsCompleted,
        bool IsCancel);

    // ══════════════════════════════════════════════════════════════════════════════
    // ORDER ITEM DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record OrderItemDto(
        Guid Id,
        Guid ProductId,
        string? ProductName,
        string? ProductImageUrl,
        int Quantity,
        decimal UnitPrice,
        decimal DiscountRate,
        decimal DiscountTotal,
        decimal TaxRate,
        decimal TaxTotal,
        decimal TotalPrice);

    public record CreateOrderItemRequest(
        Guid ProductId,
        int Quantity,
        decimal UnitPrice,
        decimal DiscountRate = 0,
        decimal TaxRate = 0);

    // ══════════════════════════════════════════════════════════════════════════════
    // ORDER PAYMENT DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record OrderPaymentDto(
        Guid Id,
        Guid OrderId,
        Guid PaymentTypeId,
        string? PaymentTypeName,
        Guid PaymentStatusId,
        string? PaymentStatusName,
        decimal Amount,
        string CurrencyCode,
        string? ReferenceNo,
        string? Note,
        DateTime PaymentDate);

    public record CreateOrderPaymentRequest(
        Guid OrderId,
        Guid PaymentTypeId,
        Guid PaymentStatusId,
        decimal Amount,
        string CurrencyCode = "TRY",
        string? ReferenceNo = null,
        string? Note = null);

    public record UpdateOrderPaymentRequest(
        Guid PaymentStatusId,
        string? ReferenceNo,
        string? Note);
}
