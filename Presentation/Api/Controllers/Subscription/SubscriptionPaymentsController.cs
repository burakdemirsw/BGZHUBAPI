using System;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.SubscriptionPayment;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SubscriptionPaymentsController : ControllerBase
    {
        private readonly ISubscriptionPaymentService _service;

        public SubscriptionPaymentsController(ISubscriptionPaymentService service)
        {
            _service = service;
        }

        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<SubscriptionPaymentResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<SubscriptionPaymentResponse>>.Success(data));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<SubscriptionPaymentResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<SubscriptionPaymentResponse>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<SubscriptionPaymentResponse>>> Create([FromBody] CreateSubscriptionPaymentRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<SubscriptionPaymentResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Abonelik ödemesi başarıyla silindi."));
        }
    }
}
