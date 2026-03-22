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
    public class PaymentStatusesController : ControllerBase
    {
        private readonly IPaymentStatusService _service;

        public PaymentStatusesController(IPaymentStatusService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<PaymentStatusDto>>>> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(x => new PaymentStatusDto(
                x.Id, x.Name, x.Description, x.IsBlocked)).ToList();
            return Ok(ApiResponse<List<PaymentStatusDto>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<PaymentStatusDto>>> GetById(Guid id)
        {
            var item = await _service.GetByIdAsync(id);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            return Ok(ApiResponse<PaymentStatusDto>.Success(new PaymentStatusDto(
                item.Id, item.Name, item.Description, item.IsBlocked)));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<PaymentStatusDto>>> Create([FromBody] CreatePaymentStatusRequest request)
        {
            var entity = new PaymentStatus
            {
                Name = request.Name,
                Description = request.Description
            };
            var created = await _service.CreateAsync(entity);
            return Ok(ApiResponse<PaymentStatusDto>.Created(new PaymentStatusDto(
                created.Id, created.Name, created.Description, created.IsBlocked)));
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<PaymentStatusDto>>> Update(Guid id, [FromBody] UpdatePaymentStatusRequest request)
        {
            var entity = await _service.GetByIdAsync(id);
            if (entity == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.IsBlocked = request.IsBlocked;

            var updated = await _service.UpdateAsync(entity);
            return Ok(ApiResponse<PaymentStatusDto>.Success(new PaymentStatusDto(
                updated.Id, updated.Name, updated.Description, updated.IsBlocked)));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Ödeme durumu başarıyla silindi."));
        }
    }
}
