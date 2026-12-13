using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Dashboard;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Ai.Application.Services;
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
        private readonly IAiRequestLogService _aiRequestLogService;
        private readonly IUserRepository _userRepository;
        private readonly IRoleUserService _roleUserService;

        public DashboardController(
            IDashboardService dashboardService,
            IAiRequestLogService aiRequestLogService,
            IUserRepository userRepository,
            IRoleUserService roleUserService)
        {
            _dashboardService = dashboardService;
            _aiRequestLogService = aiRequestLogService;
            _userRepository = userRepository;
            _roleUserService = roleUserService;
        }

        /// <summary>
        /// Şirket ve tarih aralığına göre sohbet raporunu döner. AI maliyeti yalnız Sistem Yöneticisi'ne dolu gelir.
        /// </summary>
        [HttpGet("{companyId:guid}/reports/conversations")]
        public async Task<ActionResult<ApiResponse<ConversationUsageReportResponse>>> GetConversationReport(
            Guid companyId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            CancellationToken cancellationToken)
        {
            await ValidateCompanyAccessAsync(companyId);

            var (normalizedStartDate, normalizedEndDate) = NormalizeDateRange(startDate, endDate);
            var data = await _dashboardService.GetConversationUsageReportAsync(companyId, normalizedStartDate, normalizedEndDate);
            if (!await _roleUserService.IsInRoleAsync(GetUserIdFromClaims(), RoleNames.SystemAdmin, cancellationToken))
                data = data.WithoutCosts();
            return Ok(ApiResponse<ConversationUsageReportResponse>.Success(data));
        }

        /// <summary>
        /// Şirket ve tarih aralığına göre AI maliyet raporunu döner (yalnız Sistem Yöneticisi).
        /// </summary>
        [HttpGet("{companyId:guid}/reports/ai-cost")]
        [SystemAdminRequired]
        public async Task<ActionResult<ApiResponse<AiCostReportResponse>>> GetAiCostReport(
            Guid companyId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            [FromQuery] string? model,
            CancellationToken cancellationToken)
        {
            await ValidateCompanyAccessAsync(companyId);

            var (normalizedStartDate, normalizedEndDate) = NormalizeDateRange(startDate, endDate);
            var filter = new AiReportFilterRequest(companyId, normalizedStartDate, normalizedEndDate, model);

            var data = await _aiRequestLogService.GetCostReportAsync(filter);
           return Ok(ApiResponse<AiCostReportResponse>.Success(data));
        }

        /// <summary>
        /// Şirket ve tarih aralığına göre cevaplanamayan işlem raporunu döner.
        /// </summary>
        [HttpGet("{companyId:guid}/reports/unanswered-operations")]
        public async Task<ActionResult<ApiResponse<UnansweredOperationsReportResponse>>> GetUnansweredOperationsReport(
            Guid companyId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            [FromQuery] int limit = 100,
            CancellationToken cancellationToken = default)
        {
            await ValidateCompanyAccessAsync(companyId);

            var (normalizedStartDate, normalizedEndDate) = NormalizeDateRange(startDate, endDate);
            var data = await _dashboardService.GetUnansweredOperationsReportAsync(companyId, normalizedStartDate, normalizedEndDate, limit);
            return Ok(ApiResponse<UnansweredOperationsReportResponse>.Success(data));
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

        private static (DateTime StartDate, DateTime EndDate) NormalizeDateRange(DateTime? startDate, DateTime? endDate)
        {
            var normalizedEndDay = (endDate ?? DateTime.UtcNow).Date;
            var normalizedStartDate = (startDate ?? normalizedEndDay.AddDays(-6)).Date;

            if (normalizedStartDate > normalizedEndDay)
                throw new ArgumentException("Başlangıç tarihi, bitiş tarihinden büyük olamaz.");

            var normalizedEndDate = normalizedEndDay.AddDays(1).AddTicks(-1);
            return (normalizedStartDate, normalizedEndDate);
        }
    }
}
