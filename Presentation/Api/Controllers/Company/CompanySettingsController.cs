using System;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Company;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CompanySettingsController : ControllerBase
    {
        private readonly ICompanySettingService _service;

        public CompanySettingsController(ICompanySettingService service)
        {
            _service = service;
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<CompanySettingResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<CompanySettingResponse>.Success(data));
        }

        [HttpGet("by-company/{companyId:guid}")]
        public async Task<ActionResult<ApiResponse<CompanySettingResponse>>> GetByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            var data = await _service.GetByCompanyIdAsync(companyId);
            return Ok(ApiResponse<CompanySettingResponse>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<CompanySettingResponse>>> Create([FromBody] CreateCompanySettingRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<CompanySettingResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateCompanySettingRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket ayarı başarıyla güncellendi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket ayarı başarıyla silindi."));
        }
    }
}
