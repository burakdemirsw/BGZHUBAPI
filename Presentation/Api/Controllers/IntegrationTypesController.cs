using Application.DTOs.IntegrationType;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class IntegrationTypesController : ControllerBase
{
    private readonly IIntegrationTypeService _integrationTypeService;

    public IntegrationTypesController(IIntegrationTypeService integrationTypeService)
    {
        _integrationTypeService = integrationTypeService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _integrationTypeService.GetAllAsync();
        return Ok(ApiResponse<List<IntegrationTypeResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _integrationTypeService.GetByIdAsync(id);
        return Ok(ApiResponse<IntegrationTypeResponse>.Success(data));
    }

    [HttpGet("by-code/{code}")]
    public async Task<IActionResult> GetByCodeAsync(string code)
    {
        var data = await _integrationTypeService.GetByCodeAsync(code);
        return Ok(ApiResponse<IntegrationTypeResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateIntegrationTypeRequest request)
    {
        var data = await _integrationTypeService.CreateAsync(request);
        var response = ApiResponse<IntegrationTypeResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateIntegrationTypeRequest request)
    {
        await _integrationTypeService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Entegrasyon türü başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _integrationTypeService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Entegrasyon türü başarıyla silindi."));
    }
}
