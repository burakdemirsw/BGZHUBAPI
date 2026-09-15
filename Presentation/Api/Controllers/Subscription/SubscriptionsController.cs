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
        public async Task<ActionResult<ApiResponse<PagedResult<SubscriptionResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<SubscriptionResponse>>.Success(data));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<SubscriptionResponse>.Success(data));
        }

        [HttpGet("company/{companyId:guid}/active")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> GetActiveByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            var data = await _service.GetActiveByCompanyIdAsync(companyId);
            if (data is null)
                return Ok(ApiResponse<SubscriptionResponse>.Success(null!));

            return Ok(ApiResponse<SubscriptionResponse>.Success(data));
        }

        /// <summary>
        /// Firma'nın aktif aboneliğini; plan bilgisi, mesaj sayaçları,
        /// kullanım yüzdesi, kalan gün, ödeme geçmişi ve dönemsel kullanım
        /// istatistikleriyle birlikte döner.
        /// </summary>
        [HttpGet("company/{companyId:guid}/detail")]
        public async Task<ActionResult<ApiResponse<CompanySubscriptionDetailResponse>>> GetCompanyDetail(Guid companyId, CancellationToken cancellationToken)
        {
            var data = await _service.GetCompanySubscriptionDetailAsync(companyId);
            return Ok(ApiResponse<CompanySubscriptionDetailResponse>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> Create([FromBody] CreateSubscriptionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<SubscriptionResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateSubscriptionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla güncellendi."));
        }

        [HttpPost("cancel/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Cancel(Guid id, [FromQuery] Guid cancelledUserId, CancellationToken cancellationToken)
        {
            await _service.CancelAsync(id, cancelledUserId);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla iptal edildi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla silindi."));
        }

        /// <summary>
        /// Abonelik değiştirir. Mevcut abonelikteki kalan mesaj hakkı yeni aboneliğe aktarılır.
        /// </summary>
        [HttpPost("change-subscription")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> ChangeSubscription([FromBody] ChangeSubscriptionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.ChangeSubscriptionAsync(request);
            return Ok(ApiResponse<SubscriptionResponse>.Created(data));
        }

        /// <summary>
        /// Firmanın aktif aboneliğini yeni plana geçirir.
        /// Kalan mesaj hakkı yeni aboneliğe aktarılır.
        /// </summary>
        [HttpPost("company/{companyId:guid}/change-subscription")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> ChangeSubscriptionByCompany(
            Guid companyId,
            [FromQuery] Guid newPlanId,
            CancellationToken cancellationToken)
        {
            var data = await _service.ChangeSubscriptionAsync(new ChangeSubscriptionRequest(companyId, newPlanId));
            return Ok(ApiResponse<SubscriptionResponse>.Created(data));
        }
    }
}
