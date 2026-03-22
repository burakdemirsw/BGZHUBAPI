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
    public class OrderStatusesController : ControllerBase
    {
        private readonly IOrderStatusService _service;

        public OrderStatusesController(IOrderStatusService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<OrderStatusDto>>>> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(x => new OrderStatusDto(
                x.Id, x.Name, x.Description, x.IsBlocked)).ToList();
            return Ok(ApiResponse<List<OrderStatusDto>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<OrderStatusDto>>> GetById(Guid id)
        {
            var item = await _service.GetByIdAsync(id);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            return Ok(ApiResponse<OrderStatusDto>.Success(new OrderStatusDto(
                item.Id, item.Name, item.Description, item.IsBlocked)));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<OrderStatusDto>>> Create([FromBody] CreateOrderStatusRequest request)
        {
            var entity = new OrderStatus
            {
                Name = request.Name,
                Description = request.Description
            };
            var created = await _service.CreateAsync(entity);
            return Ok(ApiResponse<OrderStatusDto>.Created(new OrderStatusDto(
                created.Id, created.Name, created.Description, created.IsBlocked)));
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<OrderStatusDto>>> Update(Guid id, [FromBody] UpdateOrderStatusRequest request)
        {
            var entity = await _service.GetByIdAsync(id);
            if (entity == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.IsBlocked = request.IsBlocked;

            var updated = await _service.UpdateAsync(entity);
            return Ok(ApiResponse<OrderStatusDto>.Success(new OrderStatusDto(
                updated.Id, updated.Name, updated.Description, updated.IsBlocked)));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Sipariş durumu başarıyla silindi."));
        }
    }
}
