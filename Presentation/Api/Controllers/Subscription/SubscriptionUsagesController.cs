using System;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.SubscriptionUsage;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [SystemAdminRequired]
    public class SubscriptionUsagesController : ControllerBase
    {
        private readonly ISubscriptionUsageService _service;

        public SubscriptionUsagesController(ISubscriptionUsageService service)
        {
            _service = service;
        }

        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<SubscriptionUsageResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<SubscriptionUsageResponse>>.Success(data));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<SubscriptionUsageResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<SubscriptionUsageResponse>.Success(data));
        }

        [HttpGet("company/{companyId:guid}/current")]
        public async Task<ActionResult<ApiResponse<SubscriptionUsageResponse>>> GetCurrentByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            var data = await _service.GetCurrentByCompanyIdAsync(companyId);
            if (data is null)
                return Ok(ApiResponse<SubscriptionUsageResponse>.Success(null!));

            return Ok(ApiResponse<SubscriptionUsageResponse>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<SubscriptionUsageResponse>>> Create([FromBody] CreateSubscriptionUsageRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<SubscriptionUsageResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateSubscriptionUsageRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Kullanım kaydı başarıyla güncellendi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Kullanım kaydı başarıyla silindi."));
        }
    }
}
