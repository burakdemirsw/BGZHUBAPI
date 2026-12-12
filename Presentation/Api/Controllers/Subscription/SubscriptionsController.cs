using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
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
        private readonly ISubscriptionOverviewService _overviewService;
        private readonly ISubscriptionLifecycleService _lifecycleService;
        private readonly ICompanyAccessService _companyAccess;

        public SubscriptionsController(
            ISubscriptionService service,
            ISubscriptionOverviewService overviewService,
            ISubscriptionLifecycleService lifecycleService,
            ICompanyAccessService companyAccess)
        {
            _service = service;
            _overviewService = overviewService;
            _lifecycleService = lifecycleService;
            _companyAccess = companyAccess;
        }

        private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        /// <summary>Oturumdaki kullanıcının şirketinin paketi, kalan süresi ve kullanımı (Aboneliğim).</summary>
        [HttpGet("my")]
        public async Task<ActionResult<ApiResponse<SubscriptionOverviewResponse>>> GetMine(CancellationToken cancellationToken)
        {
            var data = await _overviewService.GetOverviewAsync(CurrentUserId, cancellationToken);
            return Ok(ApiResponse<SubscriptionOverviewResponse>.Success(data));
        }

        /// <summary>Kısa abonelik durumu (Uygulamalar ekranındaki uyarı).</summary>
        [HttpGet("my-state")]
        public async Task<ActionResult<ApiResponse<SubscriptionStateResponse>>> GetMyState(CancellationToken cancellationToken)
        {
            var data = await _overviewService.GetStateAsync(CurrentUserId, cancellationToken);
            return Ok(ApiResponse<SubscriptionStateResponse>.Success(data));
        }

        /// <summary>Şirkete paket atar ya da süresini uzatır; alınan tutar verilirse ödeme kaydı da yazar.</summary>
        [SystemAdminRequired]
        [HttpPost("assign")]
        public async Task<ActionResult<ApiResponse<object>>> Assign([FromBody] AssignSubscriptionRequest request, CancellationToken cancellationToken)
        {
            await _lifecycleService.AssignAsync(request, CurrentUserId, cancellationToken);
            return Ok(ApiResponse<object>.NoContent("Paket atandı."));
        }

        [SystemAdminRequired]
        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<SubscriptionResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<SubscriptionResponse>>.Success(data));
        }

        [SystemAdminRequired]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<SubscriptionResponse>.Success(data));
        }

        [HttpGet("company/{companyId:guid}/active")]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> GetActiveByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);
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
            await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);
            var data = await _service.GetCompanySubscriptionDetailAsync(companyId);
            return Ok(ApiResponse<CompanySubscriptionDetailResponse>.Success(data));
        }

        [SystemAdminRequired]
        [HttpPost]
        public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> Create([FromBody] CreateSubscriptionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<SubscriptionResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [SystemAdminRequired]
        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateSubscriptionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla güncellendi."));
        }

        [SystemAdminRequired]
        [HttpPost("cancel/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Cancel(Guid id, CancellationToken cancellationToken)
        {
            await _service.CancelAsync(id, CurrentUserId);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla iptal edildi."));
        }

        [SystemAdminRequired]
        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Abonelik başarıyla silindi."));
        }

        /// <summary>
        /// Abonelik değiştirir. Mevcut abonelikteki kalan mesaj hakkı yeni aboneliğe aktarılır.
        /// </summary>
        [SystemAdminRequired]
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
        [SystemAdminRequired]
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
