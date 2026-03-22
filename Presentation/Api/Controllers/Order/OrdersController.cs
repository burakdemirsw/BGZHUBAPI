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
        public async Task<ActionResult<ApiResponse<List<OrderListDto>>>> GetAll()
        {
            var items = await _orderService.GetAllAsync();
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<OrderDto>>> GetById(Guid id)
        {
            var item = await _orderService.GetByIdAsync(id);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            return Ok(ApiResponse<OrderDto>.Success(MapToDto(item)));
        }

        [HttpGet("integration-user/{integrationUserId:guid}")]
        public async Task<ActionResult<ApiResponse<List<OrderListDto>>>> GetByIntegrationUserId(Guid integrationUserId)
        {
            var items = await _orderService.GetByIntegrationUserIdAsync(integrationUserId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpGet("company/{companyId:guid}")]
        public async Task<ActionResult<ApiResponse<List<OrderListDto>>>> GetByCompanyId(Guid companyId)
        {
            var items = await _orderService.GetByCompanyIdAsync(companyId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        /// <summary>
        /// Şirkete ait siparişleri sayfalanmış ve filtrelenmiş olarak getirir.
        /// Müşteri bilgileri dahildir.
        /// </summary>
        [HttpGet("company/{companyId:guid}/paged")]
        public async Task<ActionResult<ApiResponse<Application.DTOs.Common.PagedResult<OrderWithCustomerResponse>>>> GetByCompanyIdPaged(Guid companyId, [FromQuery] OrderFilterRequest filter)
        {
            var data = await _orderService.GetByCompanyIdPagedAsync(companyId, filter);
            return Ok(ApiResponse<Application.DTOs.Common.PagedResult<OrderWithCustomerResponse>>.Success(data));
        }

        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<ApiResponse<List<OrderListDto>>>> GetByUserId(Guid userId)
        {
            var items = await _orderService.GetByUserIdAsync(userId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpGet("customer/{customerId:guid}")]
        public async Task<ActionResult<ApiResponse<List<OrderListDto>>>> GetByCustomerId(Guid customerId)
        {
            var items = await _orderService.GetByCustomerIdAsync(customerId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpGet("status/{statusId:guid}")]
        public async Task<ActionResult<ApiResponse<List<OrderListDto>>>> GetByStatus(Guid statusId)
        {
            var items = await _orderService.GetByStatusAsync(statusId);
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<OrderListDto>>.Success(result));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<OrderDto>>> Create([FromBody] CreateOrderRequest request)
        {
            var order = new Order
            {
                IntegrationUserId = request.IntegrationUserId,
                CompanyId = request.CompanyId,
                UserId = request.UserId,
                CustomerId = request.CustomerId,
                OrderStatusId = request.OrderStatusId,
                PaymentTypeId = request.PaymentTypeId,
                AddressId = request.AddressId,
                IntegrationOrderNo = request.IntegrationOrderNo,
                IntegrationOrderId = request.IntegrationOrderId,
                OrderDate = request.OrderDate,
                OrderTime = request.OrderTime,
                Description = request.Description,
                CurrencyCode = request.CurrencyCode,
                IsCreatedByAgent = request.IsCreatedByAgent
            };

            var createdOrder = await _orderService.CreateAsync(order);

            // Sipariş kalemlerini ekle
            if (request.Items is { Count: > 0 })
            {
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
                    await _orderItemService.CreateAsync(orderItem);
                }
            }

            var result = await _orderService.GetByIdAsync(createdOrder.Id);
            return Ok(ApiResponse<OrderDto>.Created(MapToDto(result!)));
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<OrderDto>>> Update(Guid id, [FromBody] UpdateOrderRequest request)
        {
            var entity = await _orderService.GetByIdAsync(id);
            if (entity == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            entity.OrderStatusId = request.OrderStatusId;
            entity.PaymentTypeId = request.PaymentTypeId;
            entity.AddressId = request.AddressId;
            entity.Description = request.Description;
            entity.IsCompleted = request.IsCompleted;
            entity.IsCancel = request.IsCancel;

            await _orderService.UpdateAsync(entity);

            var result = await _orderService.GetByIdAsync(id);
            return Ok(ApiResponse<OrderDto>.Success(MapToDto(result!)));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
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
                order.IntegrationUserId,
                order.CompanyId,
                order.UserId,
                order.CustomerId,
                order.Customer?.PlatformUsername,
                order.OrderStatusId,
                order.OrderStatus?.Name,
                order.PaymentTypeId,
                order.PaymentType?.Name,
                order.AddressId,
                order.IntegrationOrderNo,
                order.IntegrationOrderId,
                order.OrderDate,
                order.OrderTime,
                order.Description,
                order.CurrencyCode,
                order.IsCompleted,
                order.IsCancel,
                order.IsCreatedByAgent,
                items
            );
        }

        private static OrderListDto MapToListDto(Order order)
        {
            return new OrderListDto(
                order.Id,
                order.IntegrationOrderNo,
                order.Customer?.PlatformUsername,
                order.OrderStatus?.Name,
                order.CurrencyCode,
                order.IsCompleted,
                order.IsCancel,
                order.OrderDate,
                order.OrderItems?.Count ?? 0
            );
        }
    }
}
