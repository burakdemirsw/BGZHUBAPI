using System;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CompaniesController : ControllerBase
    {
        private readonly ICompanyService _service;

        public CompaniesController(ICompanyService service)
        {
            _service = service;
        }

        [HttpPost("paged")]
        public async Task<ActionResult<ApiResponse<PagedResult<CompanyResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
        {
            if (request.CompanyId == Guid.Empty)
                return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

            var data = await _service.GetPagedAsync(request);
            return Ok(ApiResponse<PagedResult<CompanyResponse>>.Success(data));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ApiResponse<CompanyResponse>>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var data = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<CompanyResponse>.Success(data));
        }

        [HttpGet("tax/{taxNumber}")]
        public async Task<ActionResult<ApiResponse<CompanyResponse>>> GetByTaxNumber(string taxNumber, CancellationToken cancellationToken)
        {
            var data = await _service.GetByTaxNumberAsync(taxNumber);
            return Ok(ApiResponse<CompanyResponse>.Success(data));
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponse<CompanyResponse>>> Create([FromBody] CreateCompanyRequest request, CancellationToken cancellationToken)
        {
            var data = await _service.CreateAsync(request);
            var response = ApiResponse<CompanyResponse>.Created(data);
            return CreatedAtAction(nameof(GetById), new { id = data.Id }, response);
        }

        [HttpPost("update/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateCompanyRequest request, CancellationToken cancellationToken)
        {
            await _service.UpdateAsync(id, request);
            return Ok(ApiResponse<object>.NoContent("Şirket başarıyla güncellendi."));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket başarıyla silindi."));
        }
    }
}
