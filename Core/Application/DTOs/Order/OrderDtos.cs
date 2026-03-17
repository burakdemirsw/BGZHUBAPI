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
    // CART DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record CartDto(
        Guid Id,
        Guid UserId,
        Guid? CustomerId,
        string CurrencyCode,
        List<CartItemDto> Items,
        decimal TotalAmount);

    public record CreateCartRequest(
        Guid UserId,
        Guid? CustomerId,
        string CurrencyCode = "TRY");

    public record CartItemDto(
        Guid Id,
        Guid ProductId,
        string? ProductName,
        string? ProductImageUrl,
        int Quantity,
        decimal UnitPrice,
        decimal TotalPrice);

    public record AddCartItemRequest(
        Guid CartId,
        Guid ProductId,
        int Quantity,
        decimal UnitPrice);

    public record UpdateCartItemRequest(
        int Quantity);

    // ══════════════════════════════════════════════════════════════════════════════
    // ORDER DTOs
    // ══════════════════════════════════════════════════════════════════════════════

    public record OrderDto(
        Guid Id,
        string OrderNo,
        Guid UserId,
        Guid? CustomerId,
        string? CustomerName,
        Guid OrderStatusId,
        string? OrderStatusName,
        Guid PaymentTypeId,
        string? PaymentTypeName,
        Guid AddressId,
        string CurrencyCode,
        decimal SubTotal,
        decimal DiscountTotal,
        decimal TaxTotal,
        decimal ShippingTotal,
        decimal GrandTotal,
        string? Note,
        bool IsCompleted,
        DateTime OrderDate,
        DateTime? ShippingDate,
        DateTime? DeliveryDate,
        List<OrderItemDto>? Items);

    public record OrderListDto(
        Guid Id,
        string OrderNo,
        string? CustomerName,
        string? OrderStatusName,
        decimal GrandTotal,
        string CurrencyCode,
        bool IsCompleted,
        DateTime OrderDate,
        int ItemCount);

    public record CreateOrderRequest(
        Guid UserId,
        Guid? CustomerId,
        Guid? CartId,
        Guid OrderStatusId,
        Guid PaymentTypeId,
        Guid AddressId,
        string CurrencyCode,
        decimal ShippingTotal,
        string? Note,
        List<CreateOrderItemRequest> Items);

    public record UpdateOrderRequest(
        Guid OrderStatusId,
        string? Note,
        DateTime? ShippingDate,
        DateTime? DeliveryDate,
        bool IsCompleted);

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
