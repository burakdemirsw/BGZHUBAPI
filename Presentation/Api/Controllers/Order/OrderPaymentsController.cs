using System;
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
    public class OrderPaymentsController : ControllerBase
    {
        private readonly IOrderPaymentService _service;

        public OrderPaymentsController(IOrderPaymentService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<OrderPaymentDto>>>> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(MapToDto).ToList();
            return Ok(ApiResponse<List<OrderPaymentDto>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<OrderPaymentDto>>> GetById(Guid id)
        {
            var item = await _service.GetByIdAsync(id);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            return Ok(ApiResponse<OrderPaymentDto>.Success(MapToDto(item)));
        }

        [HttpGet("order/{orderId:guid}")]
        public async Task<ActionResult<ApiResponse<List<OrderPaymentDto>>>> GetByOrderId(Guid orderId)
        {
            var items = await _service.GetByOrderIdAsync(orderId);
            var result = items.Select(MapToDto).ToList();
            return Ok(ApiResponse<List<OrderPaymentDto>>.Success(result));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<OrderPaymentDto>>> Create([FromBody] CreateOrderPaymentRequest request)
        {
            var entity = new OrderPayment
            {
                OrderId = request.OrderId,
                PaymentTypeId = request.PaymentTypeId,
                PaymentStatusId = request.PaymentStatusId,
                Amount = request.Amount,
                CurrencyCode = request.CurrencyCode,
                ReferenceNo = request.ReferenceNo,
                Note = request.Note
            };
            var created = await _service.CreateAsync(entity);

            var result = await _service.GetByIdAsync(created.Id);
            return Ok(ApiResponse<OrderPaymentDto>.Created(MapToDto(result!)));
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<OrderPaymentDto>>> Update(Guid id, [FromBody] UpdateOrderPaymentRequest request)
        {
            var entity = await _service.GetByIdAsync(id);
            if (entity == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            entity.PaymentStatusId = request.PaymentStatusId;
            entity.ReferenceNo = request.ReferenceNo;
            entity.Note = request.Note;

            await _service.UpdateAsync(entity);

            var result = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<OrderPaymentDto>.Success(MapToDto(result!)));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Ödeme başarıyla silindi."));
        }

        private static OrderPaymentDto MapToDto(OrderPayment payment)
        {
            return new OrderPaymentDto(
                payment.Id,
                payment.OrderId,
                payment.PaymentTypeId,
                payment.PaymentType?.Name,
                payment.PaymentStatusId,
                payment.PaymentStatus?.Name,
                payment.Amount,
                payment.CurrencyCode,
                payment.ReferenceNo,
                payment.Note,
                payment.PaymentDate
            );
        }
    }
}
