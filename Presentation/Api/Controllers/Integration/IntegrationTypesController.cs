using System;
using System.Linq;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.IntegrationType;
using Application.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Integration
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class IntegrationTypesController : ControllerBase
    {
        private readonly IIntegrationTypeService _service;

        public IntegrationTypesController(IIntegrationTypeService service)
        {
            _service = service;
        }

        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<IntegrationTypeResponse>>>> GetPaged([FromBody] PaginationRequest request)
        {
            // companyId zorunlu olacak - doğrulama
            if (request.CompanyId == Guid.Empty)
            {
                return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));
            }

            var result = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<IntegrationTypeResponse>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<IntegrationTypeResponse>>> GetById(Guid id)
        {
            var result = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<IntegrationTypeResponse>.Success(result));
        }

        [HttpGet("code/{code}")]
        public async Task<ActionResult<ApiResponse<IntegrationTypeResponse>>> GetByCode(string code)
        {
            var result = await _service.GetByCodeAsync(code);
            return Ok(ApiResponse<IntegrationTypeResponse>.Success(result));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<IntegrationTypeResponse>>> Create([FromBody] CreateIntegrationTypeRequest request)
        {
            var result = await _service.CreateAsync(request);
            return Ok(ApiResponse<IntegrationTypeResponse>.Created(result));
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateIntegrationTypeRequest request)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Entegrasyon tipi başarıyla güncellendi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Entegrasyon tipi başarıyla silindi."));
        }
    }
}