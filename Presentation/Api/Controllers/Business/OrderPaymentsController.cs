using System;
using System.Linq;
using System.Threading.Tasks;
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
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(MapToDto);
            return Ok(new { statusCode = 200, data = result });
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var item = await _service.GetByIdAsync(id);
            if (item == null)
                return NotFound(new { statusCode = 404, message = "Bulunamadı" });

            return Ok(new { statusCode = 200, data = MapToDto(item) });
        }

        [HttpGet("order/{orderId:guid}")]
        public async Task<IActionResult> GetByOrderId(Guid orderId)
        {
            var items = await _service.GetByOrderIdAsync(orderId);
            var result = items.Select(MapToDto);
            return Ok(new { statusCode = 200, data = result });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateOrderPaymentRequest request)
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
            return Ok(new { statusCode = 200, data = MapToDto(result!) });
        }

        [HttpPost("update/{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOrderPaymentRequest request)
        {
            var entity = await _service.GetByIdAsync(id);
            if (entity == null)
                return NotFound(new { statusCode = 404, message = "Bulunamadı" });

            entity.PaymentStatusId = request.PaymentStatusId;
            entity.ReferenceNo = request.ReferenceNo;
            entity.Note = request.Note;

            await _service.UpdateAsync(entity);

            var result = await _service.GetByIdAsync(id);
            return Ok(new { statusCode = 200, data = MapToDto(result!) });
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(new { statusCode = 200, message = "Silindi" });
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
