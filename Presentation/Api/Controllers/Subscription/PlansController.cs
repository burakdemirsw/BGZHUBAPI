using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Plan;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PlansController : ControllerBase
    {
        private readonly IPlanService _service;

        public PlansController(IPlanService service)
        {
            _service = service;
        }

        [SystemAdminRequired]
        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<PlanResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<PlanResponse>>.Success(data));
        }

        /// <summary>Satıştaki lisanslar; Abonelik ve Kredi ekranı için bütün oturumlu kullanıcılara açıktır.</summary>
        [HttpGet("active")]
        public async Task<ActionResult<ApiResponse<List<PlanResponse>>>> GetActivePlans(CancellationToken cancellationToken)
        {
            var data = await _service.GetActivePlansAsync();
            return Ok(ApiResponse<List<PlanResponse>>.Success(data));
        }

        [SystemAdminRequired]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<PlanResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<PlanResponse>.Success(data));
        }

        [SystemAdminRequired]
        [HttpPost]
        public async Task<ActionResult<ApiResponse<PlanResponse>>> Create([FromBody] CreatePlanRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<PlanResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [SystemAdminRequired]
        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdatePlanRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Plan başarıyla güncellendi."));
        }

        [SystemAdminRequired]
        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Plan başarıyla silindi."));
        }
    }
}
