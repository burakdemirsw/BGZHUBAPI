using System;
using System.Linq;
using System.Threading.Tasks;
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

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await _service.GetAllAsync();
            return Ok(new { statusCode = 200, data = result });
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _service.GetByIdAsync(id);
            return Ok(new { statusCode = 200, data = result });
        }

        [HttpGet("code/{code}")]
        public async Task<IActionResult> GetByCode(string code)
        {
            var result = await _service.GetByCodeAsync(code);
            return Ok(new { statusCode = 200, data = result });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateIntegrationTypeRequest request)
        {
            var result = await _service.CreateAsync(request);
            return Ok(new { statusCode = 200, data = result });
        }

        [HttpPost("update/{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateIntegrationTypeRequest request)
        {
            await _service.UpdateAsync(id, request);
            return Ok(new { statusCode = 200, message = "Guncellendi" });
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(new { statusCode = 200, message = "Silindi" });
        }
    }
}