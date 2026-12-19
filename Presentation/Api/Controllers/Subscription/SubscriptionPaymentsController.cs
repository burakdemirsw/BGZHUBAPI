using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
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

        /// <summary>Oturumdaki kullanıcının şirketinin ödemeleri.</summary>
        [HttpGet("my")]
        public async Task<ActionResult<ApiResponse<List<SubscriptionPaymentResponse>>>> GetMine(
            [FromServices] ISubscriptionCheckoutService checkoutService, CancellationToken cancellationToken)
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var data = await checkoutService.GetMyPaymentsAsync(userId, cancellationToken);
            return Ok(ApiResponse<List<SubscriptionPaymentResponse>>.Success(data, data.Count));
        }

        [SystemAdminRequired]
        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<SubscriptionPaymentResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<SubscriptionPaymentResponse>>.Success(data));
        }

        [SystemAdminRequired]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<SubscriptionPaymentResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<SubscriptionPaymentResponse>.Success(data));
        }

        [SystemAdminRequired]
        [HttpPost]
        public async Task<ActionResult<ApiResponse<SubscriptionPaymentResponse>>> Create([FromBody] CreateSubscriptionPaymentRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<SubscriptionPaymentResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        /// <summary>Müşterinin bildirdiği havaleyi onaylar: lisans / kredi tanımlanır, ödeme maili gider.</summary>
        [SystemAdminRequired]
        [HttpPost("approve/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Approve(
            Guid id, [FromServices] ISubscriptionCheckoutService checkoutService, CancellationToken cancellationToken)
        {
            await checkoutService.ApproveBankTransferAsync(id, cancellationToken);
            return Ok(ApiResponse<object>.NoContent("Havale onaylandı."));
        }

        /// <summary>Müşterinin bildirdiği havaleyi reddeder; nedeniyle mail gider.</summary>
        [SystemAdminRequired]
        [HttpPost("reject/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Reject(
            Guid id, [FromBody] RejectBankTransferRequest request, [FromServices] ISubscriptionCheckoutService checkoutService,
            CancellationToken cancellationToken)
        {
            await checkoutService.RejectBankTransferAsync(id, request.Reason, cancellationToken);
            return Ok(ApiResponse<object>.NoContent("Havale bildirimi reddedildi."));
        }

        [SystemAdminRequired]
        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Abonelik ödemesi başarıyla silindi."));
        }
    }
}
