using Ai.Application.Services;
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
    [AiActionApp("Abonelik ve Kredi")]
    [Route("api/[controller]")]
    [Authorize]
    public class SubscriptionsController : ControllerBase
    {
        private readonly ISubscriptionService _service;
        private readonly ISubscriptionOverviewService _overviewService;
        private readonly ISubscriptionLifecycleService _lifecycleService;

        public SubscriptionsController(
            ISubscriptionService service,
            ISubscriptionOverviewService overviewService,
            ISubscriptionLifecycleService lifecycleService)
        {
            _service = service;
            _overviewService = overviewService;
            _lifecycleService = lifecycleService;
        }

        private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        /// <summary>Oturumdaki kullanıcının şirketinin lisansları, kalan süreleri ve kullanımı (Abonelik ve Kredi).</summary>
        [AiAction("subscription.get_mine", AiAppActionKind.Read, "Şirketin lisansları, bitiş tarihleri, AI kredisi, kullanıcı ve web sitesi sayıları.", MenuUrl = MenuUrls.Subscription, HiddenFields = new[] { "creditLoad", "canPurchase", "isCardPaymentEnabled", "vatRate", "billingPhone", "billingAddress" })]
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

        /// <summary>Şirkete lisans verir ya da süresini uzatır; alınan tutar verilirse ödeme kaydı da yazar.</summary>
        [SystemAdminRequired]
        [HttpPost("assign")]
        public async Task<ActionResult<ApiResponse<object>>> Assign([FromBody] AssignSubscriptionRequest request, CancellationToken cancellationToken)
        {
            await _lifecycleService.AssignAsync(request, CurrentUserId, cancellationToken);
            return Ok(ApiResponse<object>.NoContent("Lisans verildi."));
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
    }
}
