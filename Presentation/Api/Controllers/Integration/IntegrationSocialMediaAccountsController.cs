using Application.DTOs.IntegrationSocialMediaAccount;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class IntegrationSocialMediaAccountsController : ControllerBase
{
    private readonly IIntegrationSocialMediaAccountService _service;

    public IntegrationSocialMediaAccountsController(IIntegrationSocialMediaAccountService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<IntegrationSocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<IntegrationSocialMediaAccountResponse>.Success(data));
    }

    [HttpGet("by-integration/{integrationId:guid}")]
    public async Task<IActionResult> GetByIntegrationIdAsync(Guid integrationId)
    {
        var data = await _service.GetByIntegrationIdAsync(integrationId);
        return Ok(ApiResponse<List<IntegrationSocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("by-social-media/{socialMediaAccountId:guid}")]
    public async Task<IActionResult> GetBySocialMediaAccountIdAsync(Guid socialMediaAccountId)
    {
        var data = await _service.GetBySocialMediaAccountIdAsync(socialMediaAccountId);
        return Ok(ApiResponse<List<IntegrationSocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<IntegrationSocialMediaAccountResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateIntegrationSocialMediaAccountRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<IntegrationSocialMediaAccountResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateIntegrationSocialMediaAccountRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Entegrasyon sosyal medya hesabı başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Entegrasyon sosyal medya hesabı başarıyla silindi."));
    }
}
