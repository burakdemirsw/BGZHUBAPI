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
    public class PaymentStatusesController : ControllerBase
    {
        private readonly IPaymentStatusService _service;

        public PaymentStatusesController(IPaymentStatusService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(x => new PaymentStatusDto(
                x.Id, x.Name, x.Description, x.IsBlocked));
            return Ok(new { statusCode = 200, data = result });
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var item = await _service.GetByIdAsync(id);
            if (item == null)
                return NotFound(new { statusCode = 404, message = "Bulunamadı" });

            return Ok(new { statusCode = 200, data = new PaymentStatusDto(
                item.Id, item.Name, item.Description, item.IsBlocked) });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreatePaymentStatusRequest request)
        {
            var entity = new PaymentStatus
            {
                Name = request.Name,
                Description = request.Description
            };
            var created = await _service.CreateAsync(entity);
            return Ok(new { statusCode = 200, data = new PaymentStatusDto(
                created.Id, created.Name, created.Description, created.IsBlocked) });
        }

        [HttpPost("update/{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePaymentStatusRequest request)
        {
            var entity = await _service.GetByIdAsync(id);
            if (entity == null)
                return NotFound(new { statusCode = 404, message = "Bulunamadı" });

            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.IsBlocked = request.IsBlocked;

            var updated = await _service.UpdateAsync(entity);
            return Ok(new { statusCode = 200, data = new PaymentStatusDto(
                updated.Id, updated.Name, updated.Description, updated.IsBlocked) });
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(new { statusCode = 200, message = "Silindi" });
        }
    }
}
