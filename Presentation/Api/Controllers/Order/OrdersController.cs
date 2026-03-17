using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Order;
using Application.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Business
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderService _orderService;
        private readonly IOrderItemService _orderItemService;

        public OrdersController(IOrderService orderService, IOrderItemService orderItemService)
        {
            _orderService = orderService;
            _orderItemService = orderItemService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _orderService.GetAllAsync();
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var item = await _orderService.GetByIdAsync(id);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            return Ok(ApiResponse<OrderDto>.Success(MapToDto(item)));
        }

        [HttpGet("orderNo/{orderNo}")]
        public async Task<IActionResult> GetByOrderNo(string orderNo)
        {
            var item = await _orderService.GetByOrderNoAsync(orderNo);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            return Ok(ApiResponse<OrderDto>.Success(MapToDto(item)));
        }

        [HttpGet("user/{userId:guid}")]
        public async Task<IActionResult> GetByUserId(Guid userId)
        {
            var items = await _orderService.GetByUserIdAsync(userId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpGet("customer/{customerId:guid}")]
        public async Task<IActionResult> GetByCustomerId(Guid customerId)
        {
            var items = await _orderService.GetByCustomerIdAsync(customerId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpGet("status/{statusId:guid}")]
        public async Task<IActionResult> GetByStatus(Guid statusId)
        {
            var items = await _orderService.GetByStatusAsync(statusId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateOrderRequest request)
        {
            var order = new Order
            {
                UserId = request.UserId,
                CustomerId = request.CustomerId,
                CartId = request.CartId,
                OrderStatusId = request.OrderStatusId,
                PaymentTypeId = request.PaymentTypeId,
                AddressId = request.AddressId,
                CurrencyCode = request.CurrencyCode,
                ShippingTotal = request.ShippingTotal,
                Note = request.Note
            };

            var createdOrder = await _orderService.CreateAsync(order);

            // Sipariş kalemlerini ekle
            decimal subTotal = 0;
            decimal discountTotal = 0;
            decimal taxTotal = 0;

            foreach (var itemRequest in request.Items)
            {
                var orderItem = new OrderItem
                {
                    OrderId = createdOrder.Id,
                    ProductId = itemRequest.ProductId,
                    Quantity = itemRequest.Quantity,
                    UnitPrice = itemRequest.UnitPrice,
                    DiscountRate = itemRequest.DiscountRate,
                    TaxRate = itemRequest.TaxRate
                };
                var created = await _orderItemService.CreateAsync(orderItem);

                subTotal += itemRequest.UnitPrice * itemRequest.Quantity;
                discountTotal += created.DiscountTotal;
                taxTotal += created.TaxTotal;
            }

            // Sipariş toplamlarını güncelle
            createdOrder.SubTotal = subTotal;
            createdOrder.DiscountTotal = discountTotal;
            createdOrder.TaxTotal = taxTotal;
            createdOrder.GrandTotal = subTotal - discountTotal + taxTotal + createdOrder.ShippingTotal;
            await _orderService.UpdateAsync(createdOrder);

            var result = await _orderService.GetByIdAsync(createdOrder.Id);
            return Ok(ApiResponse<OrderDto>.Created(MapToDto(result!)));
        }

        [HttpPost("update/{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOrderRequest request)
        {
            var entity = await _orderService.GetByIdAsync(id);
            if (entity == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            entity.OrderStatusId = request.OrderStatusId;
            entity.Note = request.Note;
            entity.ShippingDate = request.ShippingDate;
            entity.DeliveryDate = request.DeliveryDate;
            entity.IsCompleted = request.IsCompleted;

            await _orderService.UpdateAsync(entity);

            var result = await _orderService.GetByIdAsync(id);
            return Ok(ApiResponse<OrderDto>.Success(MapToDto(result!)));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _orderService.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Sipariş başarıyla silindi."));
        }

        private static OrderDto MapToDto(Order order)
        {
            var items = order.OrderItems?.Select(oi => new OrderItemDto(
                oi.Id,
                oi.ProductId,
                oi.Product?.Name,
                oi.Product?.ImageUrl,
                oi.Quantity,
                oi.UnitPrice,
                oi.DiscountRate,
                oi.DiscountTotal,
                oi.TaxRate,
                oi.TaxTotal,
                oi.TotalPrice
            )).ToList();

            return new OrderDto(
                order.Id,
                order.OrderNo,
                order.UserId,
                order.CustomerId,
                order.CustomerId?.ToString(),
                order.OrderStatusId,
                order.OrderStatus?.Name,
                order.PaymentTypeId,
                order.PaymentType?.Name,
                order.AddressId,
                order.CurrencyCode,
                order.SubTotal,
                order.DiscountTotal,
                order.TaxTotal,
                order.ShippingTotal,
                order.GrandTotal,
                order.Note,
                order.IsCompleted,
                order.OrderDate,
                order.ShippingDate,
                order.DeliveryDate,
                items
            );
        }

        private static OrderListDto MapToListDto(Order order)
        {
            return new OrderListDto(
                order.Id,
                order.OrderNo,
                order.CustomerId?.ToString(),
                order.OrderStatus?.Name,
                order.GrandTotal,
                order.CurrencyCode,
                order.IsCompleted,
                order.OrderDate,
                order.OrderItems?.Count ?? 0
            );
        }
    }
}
