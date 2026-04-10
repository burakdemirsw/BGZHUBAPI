using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Dashboard;
using Application.Repositories;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Dashboard
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;
        private readonly IUserRepository _userRepository;

        public DashboardController(IDashboardService dashboardService, IUserRepository userRepository)
        {
            _dashboardService = dashboardService;
            _userRepository = userRepository;
        }

        /// <summary>
        /// Bu ayki müşteri, ürün, sipariş sayısı ve ciro bilgisi.
        /// </summary>
        [HttpGet("{companyId:guid}/monthly-summary")]
        public async Task<ActionResult<ApiResponse<MonthlySummaryResponse>>> GetMonthlySummary(Guid companyId)
        {
            await ValidateCompanyAccessAsync(companyId);
            var data = await _dashboardService.GetMonthlySummaryAsync(companyId);
            return Ok(ApiResponse<MonthlySummaryResponse>.Success(data));
        }

        /// <summary>
        /// Son X günlük günlük satış istatistikleri. Varsayılan 7 gün.
        /// </summary>
        [HttpGet("{companyId:guid}/daily-sales")]
        public async Task<ActionResult<ApiResponse<DailySalesResponse>>> GetDailySales(Guid companyId, [FromQuery] int days = 7)
        {
            await ValidateCompanyAccessAsync(companyId);
            var data = await _dashboardService.GetDailySalesAsync(companyId, days);
            return Ok(ApiResponse<DailySalesResponse>.Success(data));
        }

        /// <summary>
        /// Şirkete ait IntegrationUser ve SocialMediaAccount sayıları.
        /// </summary>
        [HttpGet("{companyId:guid}/integration-counts")]
        public async Task<ActionResult<ApiResponse<IntegrationCountsResponse>>> GetIntegrationCounts(Guid companyId)
        {
            await ValidateCompanyAccessAsync(companyId);
            var data = await _dashboardService.GetIntegrationCountsAsync(companyId);
            return Ok(ApiResponse<IntegrationCountsResponse>.Success(data));
        }

        /// <summary>
        /// Son X günlük AI ile yanıtlanan mesaj sayısı. Varsayılan 7 gün.
        /// </summary>
        [HttpGet("{companyId:guid}/ai-replies")]
        public async Task<ActionResult<ApiResponse<DailyAiRepliesResponse>>> GetDailyAiReplies(Guid companyId, [FromQuery] int days = 7)
        {
            await ValidateCompanyAccessAsync(companyId);
            var data = await _dashboardService.GetDailyAiRepliesAsync(companyId, days);
            return Ok(ApiResponse<DailyAiRepliesResponse>.Success(data));
        }

        /// <summary>
        /// Şirkete ait aktif abonelik bilgisini döner.
        /// </summary>
        [HttpGet("{companyId:guid}/subscription-summary")]
        public async Task<ActionResult<ApiResponse<SubscriptionSummaryResponse>>> GetSubscriptionSummary(Guid companyId)
        {
            await ValidateCompanyAccessAsync(companyId);
            var data = await _dashboardService.GetSubscriptionSummaryAsync(companyId);
            return Ok(ApiResponse<SubscriptionSummaryResponse>.Success(data));
        }

        /// <summary>
        /// Son X günlük tarih bazında sohbet sayılarını döner. Varsayılan 7 gün.
        /// </summary>
        [HttpGet("{companyId:guid}/daily-conversations")]
        public async Task<ActionResult<ApiResponse<DailyConversationsResponse>>> GetDailyConversations(Guid companyId, [FromQuery] int days = 7)
        {
            await ValidateCompanyAccessAsync(companyId);
            var data = await _dashboardService.GetDailyConversationsAsync(companyId, days);
            return Ok(ApiResponse<DailyConversationsResponse>.Success(data));
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // PRIVATE HELPER METHODS
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Access token'daki kullanıcının CompanyId'si ile istekteki companyId eşleşmezse 403 fırlatır.
        /// </summary>
        private async Task ValidateCompanyAccessAsync(Guid companyId)
        {
            var userId = GetUserIdFromClaims();

            var user = await _userRepository.GetByIdAsync(userId);
            if (user is null)
                throw new UnauthorizedAccessException("Kullanıcı bulunamadı.");

            if (user.CompanyId != companyId)
                throw new UnauthorizedAccessException("Bu şirkete erişim yetkiniz bulunmamaktadır.");
        }

        private Guid GetUserIdFromClaims()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value
                ?? User.FindFirst("userId")?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
                throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

            return userId;
        }
    }
}
