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
        Guid IntegrationUserId,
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
        Guid IntegrationUserId,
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

    // ══════════════════════════════════════════════════════════════════════════════
    // ORDER FILTER & PAGED RESPONSE DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Sipariş filtreleme parametreleri.
    /// </summary>
    public record OrderFilterRequest(
        Guid CompanyId,
        int PageNumber = 1,
        int PageSize = 20,
        string? SearchTerm = null,
        Guid? OrderStatusId = null,
        Guid? PaymentTypeId = null,
        Guid? CustomerId = null,
        Guid? UserId = null,
        DateOnly? StartDate = null,
        DateOnly? EndDate = null,
        bool? IsCompleted = null,
        bool? IsCancel = null,
        string? SortBy = null,
        bool SortDescending = true);

    /// <summary>
    /// Müşteri detaylarıyla birlikte sipariş response'u.
    /// </summary>
    public record OrderWithCustomerResponse(
        Guid Id,
        string? IntegrationOrderNo,
        string? IntegrationOrderId,
        DateOnly OrderDate,
        TimeOnly OrderTime,
        string? Description,
        string CurrencyCode,
        bool IsCompleted,
        bool IsCancel,
        bool IsCreatedByAgent,
        int ItemCount,
        decimal TotalAmount,
        OrderStatusSummary? OrderStatus,
        PaymentTypeSummary? PaymentType,
        OrderCustomerSummary? Customer,
        List<OrderItemSummary> OrderItems,
        List<OrderPaymentSummary> OrderPayments,
        OrderAddressSummary? Address);

    public record OrderStatusSummary(
        Guid Id,
        string? Name);

    public record PaymentTypeSummary(
        Guid Id,
        string? Name);

    public record OrderCustomerSummary(
        Guid Id,
        string PlatformAccountId,
        string PlatformUsername,
        string PlatformName,
        bool IsBlocked);

    public record OrderItemSummary(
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

    public record OrderPaymentSummary(
        Guid Id,
        Guid PaymentTypeId,
        string? PaymentTypeName,
        Guid PaymentStatusId,
        string? PaymentStatusName,
        decimal Amount,
        string CurrencyCode,
        string? ReferenceNo,
        DateTime PaymentDate);

    public record OrderAddressSummary(
        Guid Id,
        string AddressLine,
        string? PostalCode,
        bool IsDefault);
}
