using System;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Subscription;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SubscriptionsController : ControllerBase
    {
        private readonly ISubscriptionService _service;

        public SubscriptionsController(ISubscriptionService service)
        {
            _service = service;
        }

        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<SubscriptionResponse>>>> GetPaged([FromBody] PaginationRequest request)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<SubscriptionResponse>>.Success(data));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> GetById(Guid id)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<SubscriptionResponse>.Success(data));
        }

        [HttpGet("company/{companyId:guid}/active")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> GetActiveByCompanyId(Guid companyId)
        {
            var data = await _service.GetActiveByCompanyIdAsync(companyId);
            if (data is null)
                return Ok(ApiResponse<SubscriptionResponse>.Success(null!));

            return Ok(ApiResponse<SubscriptionResponse>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> Create([FromBody] CreateSubscriptionRequest request)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<SubscriptionResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateSubscriptionRequest request)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla güncellendi."));
        }

        [HttpPost("cancel/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Cancel(Guid id, [FromQuery] Guid cancelledUserId)
        {
            await _service.CancelAsync(id, cancelledUserId);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla iptal edildi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla silindi."));
        }
    }
}
