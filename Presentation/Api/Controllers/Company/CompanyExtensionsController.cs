using System;
using System.Collections.Generic;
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
    public class CompanyExtensionsController : ControllerBase
    {
        private readonly ICompanyExtensionService _service;

        public CompanyExtensionsController(ICompanyExtensionService service)
        {
            _service = service;
        }

        [HttpGet("definitions")]
        public async Task<ActionResult<ApiResponse<List<ExtensionDefinitionResponse>>>> GetDefinitions(CancellationToken cancellationToken)
        {
            var data = await _service.GetDefinitionsAsync();
            return Ok(ApiResponse<List<ExtensionDefinitionResponse>>.Success(data));
        }

        [HttpPost("definitions")]
        public async Task<ActionResult<ApiResponse<ExtensionDefinitionResponse>>> CreateDefinition([FromBody] CreateExtensionDefinitionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateDefinitionAsync(request);
            var response = ApiResponse<ExtensionDefinitionResponse>.Created(data);
            return CreatedAtAction(nameof(GetDefinitions), routeValues: null, value: response);
        }

        [HttpPost("definitions/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateDefinition(Guid id, [FromBody] UpdateExtensionDefinitionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateDefinitionAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Extension tanımı başarıyla güncellendi."));
        }

        [HttpPost("definitions/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteDefinition(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteDefinitionAsync(id);
            return Ok(ApiResponse<object>.NoContent("Extension tanımı başarıyla silindi."));
        }

        [HttpGet("by-company/{companyId:guid}")]
        public async Task<ActionResult<ApiResponse<List<CompanyExtensionResponse>>>> GetByCompanyId(Guid companyId, CancellationToken cancellationToken)
        {
            var data = await _service.GetCompanyExtensionsAsync(companyId);
            return Ok(ApiResponse<List<CompanyExtensionResponse>>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<CompanyExtensionResponse>>> Create([FromBody] CreateCompanyExtensionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateCompanyExtensionAsync(request);
            var response = ApiResponse<CompanyExtensionResponse>.Created(data);
            return CreatedAtAction(nameof(GetByCompanyId), new { companyId = data.CompanyId }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateCompanyExtensionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateCompanyExtensionAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket extension kaydı başarıyla güncellendi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteCompanyExtensionAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket extension kaydı başarıyla silindi."));
        }

        [HttpGet("settings/{companyId:guid}/{extensionId:guid}")]
        public async Task<ActionResult<ApiResponse<List<CompanyExtensionSettingResponse>>>> GetSettings(Guid companyId, Guid extensionId, CancellationToken cancellationToken)
        {
            var data = await _service.GetSettingsAsync(companyId, extensionId);
            return Ok(ApiResponse<List<CompanyExtensionSettingResponse>>.Success(data));
        }

        [HttpPost("settings")]
        public async Task<ActionResult<ApiResponse<CompanyExtensionSettingResponse>>> CreateSetting([FromBody] CreateCompanyExtensionSettingRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateSettingAsync(request);
            var response = ApiResponse<CompanyExtensionSettingResponse>.Created(data);
            return CreatedAtAction(nameof(GetSettings), new { companyId = data.CompanyId, extensionId = data.ExtensionId }, response);
        }

        [HttpPost("settings/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateSetting(Guid id, [FromBody] UpdateCompanyExtensionSettingRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateSettingAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket extension ayarı başarıyla güncellendi."));
        }

        [HttpPost("settings/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteSetting(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteSettingAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket extension ayarı başarıyla silindi."));
        }

        [HttpGet("definitions/{extensionId}/setting-keys")]
        public async Task<ActionResult<ApiResponse<List<ExtensionSettingDefinitionResponse>>>> GetSettingDefinitions(string extensionId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(extensionId, out var parsedExtensionId))
                return BadRequest(ApiResponse<object>.Fail("Geçersiz extension id.", 400));

            var data = await _service.GetSettingDefinitionsAsync(parsedExtensionId);
            return Ok(ApiResponse<List<ExtensionSettingDefinitionResponse>>.Success(data));
        }

        [HttpPost("definitions/setting-keys")]
        public async Task<ActionResult<ApiResponse<ExtensionSettingDefinitionResponse>>> CreateSettingDefinition([FromBody] CreateExtensionSettingDefinitionRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateSettingDefinitionAsync(request);
            var response = ApiResponse<ExtensionSettingDefinitionResponse>.Created(data);
            return CreatedAtAction(nameof(GetSettingDefinitions), new { extensionId = data.ExtensionId }, response);
        }

        [HttpPost("definitions/setting-keys/update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> UpdateSettingDefinition(Guid id, [FromBody] UpdateExtensionSettingDefinitionRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateSettingDefinitionAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Extension ayar alanı başarıyla güncellendi."));
        }

        [HttpPost("definitions/setting-keys/delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteSettingDefinition(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteSettingDefinitionAsync(id);
            return Ok(ApiResponse<object>.NoContent("Extension ayar alanı başarıyla silindi."));
        }
    }
}
