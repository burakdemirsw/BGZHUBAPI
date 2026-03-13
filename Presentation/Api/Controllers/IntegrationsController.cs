using Application.DTOs.Integration;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class IntegrationsController : ControllerBase
{
    private readonly IIntegrationService _appService;

    public IntegrationsController(IIntegrationService IntegrationService)
    {
        _appService = IntegrationService;
    }

    // ══════════════════════════════════════
    //  APPLICATION
    // ══════════════════════════════════════

    [HttpGet("applications")]
    public async Task<IActionResult> GetAllApplicationsAsync()
    {
        var data = await _appService.GetAllApplicationsAsync();
        return Ok(ApiResponse<List<ApplicationResponse>>.Success(data));
    }

    [HttpGet("applications/{id:guid}")]
    public async Task<IActionResult> GetApplicationByIdAsync(Guid id)
    {
        var data = await _appService.GetApplicationByIdAsync(id);
        return Ok(ApiResponse<ApplicationResponse>.Success(data));
    }

    [HttpPost("applications")]
    public async Task<IActionResult> CreateApplicationAsync([FromBody] CreateApplicationRequest request)
    {
        var data = await _appService.CreateApplicationAsync(request);
        var response = ApiResponse<ApplicationResponse>.Created(data);
        return CreatedAtAction("GetApplicationById", new { id = data.Id }, response);
    }

    [HttpPost("update/applications/{id:guid}")]
    public async Task<IActionResult> UpdateApplicationAsync(Guid id, [FromBody] UpdateApplicationRequest request)
    {
        await _appService.UpdateApplicationAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Uygulama başarıyla güncellendi."));
    }

    [HttpPost("delete/applications/{id:guid}")]
    public async Task<IActionResult> DeleteApplicationAsync(Guid id)
    {
        await _appService.DeleteApplicationAsync(id);
        return Ok(ApiResponse<object>.NoContent("Uygulama başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  APPLICATION USER
    // ══════════════════════════════════════

    [HttpGet("users")]
    public async Task<IActionResult> GetAllApplicationUsersAsync()
    {
        var data = await _appService.GetAllApplicationUsersAsync();
        return Ok(ApiResponse<List<ApplicationUserResponse>>.Success(data));
    }

    [HttpGet("users/{id:guid}")]
    public async Task<IActionResult> GetApplicationUserByIdAsync(Guid id)
    {
        var data = await _appService.GetApplicationUserByIdAsync(id);
        return Ok(ApiResponse<ApplicationUserResponse>.Success(data));
    }

    [HttpGet("applications/{IntegrationId:guid}/users")]
    public async Task<IActionResult> GetApplicationUsersByApplicationIdAsync(Guid IntegrationId)
    {
        var data = await _appService.GetApplicationUsersByApplicationIdAsync(IntegrationId);
        return Ok(ApiResponse<List<ApplicationUserResponse>>.Success(data));
    }

    [HttpGet("users/by-user/{userId:guid}")]
    public async Task<IActionResult> GetApplicationUsersByUserIdAsync(Guid userId)
    {
        var data = await _appService.GetApplicationUsersByUserIdAsync(userId);
        return Ok(ApiResponse<List<ApplicationUserResponse>>.Success(data));
    }

    [HttpPost("users")]
    public async Task<IActionResult> CreateApplicationUserAsync([FromBody] CreateApplicationUserRequest request)
    {
        var data = await _appService.CreateApplicationUserAsync(request);
        var response = ApiResponse<ApplicationUserResponse>.Created(data);
        return CreatedAtAction("GetApplicationUserById", new { id = data.Id }, response);
    }

    [HttpPost("update/users/{id:guid}")]
    public async Task<IActionResult> UpdateApplicationUserAsync(Guid id, [FromBody] UpdateApplicationUserRequest request)
    {
        await _appService.UpdateApplicationUserAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Uygulama-Kullanıcı ilişkisi başarıyla güncellendi."));
    }

    [HttpPost("delete/users/{id:guid}")]
    public async Task<IActionResult> DeleteApplicationUserAsync(Guid id)
    {
        await _appService.DeleteApplicationUserAsync(id);
        return Ok(ApiResponse<object>.NoContent("Uygulama-Kullanıcı ilişkisi başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  APPLICATION PROPERTY
    // ══════════════════════════════════════

    [HttpGet("properties")]
    public async Task<IActionResult> GetAllApplicationPropertiesAsync()
    {
        var data = await _appService.GetAllApplicationPropertiesAsync();
        return Ok(ApiResponse<List<ApplicationPropertyResponse>>.Success(data));
    }

    [HttpGet("properties/{id:guid}")]
    public async Task<IActionResult> GetApplicationPropertyByIdAsync(Guid id)
    {
        var data = await _appService.GetApplicationPropertyByIdAsync(id);
        return Ok(ApiResponse<ApplicationPropertyResponse>.Success(data));
    }

    [HttpGet("applications/{IntegrationId:guid}/properties")]
    public async Task<IActionResult> GetApplicationPropertiesByApplicationIdAsync(Guid IntegrationId)
    {
        var data = await _appService.GetApplicationPropertiesByApplicationIdAsync(IntegrationId);
        return Ok(ApiResponse<List<ApplicationPropertyResponse>>.Success(data));
    }

    [HttpGet("properties/by-user/{userId:guid}")]
    public async Task<IActionResult> GetApplicationPropertiesByUserIdAsync(Guid userId)
    {
        var data = await _appService.GetApplicationPropertiesByUserIdAsync(userId);
        return Ok(ApiResponse<List<ApplicationPropertyResponse>>.Success(data));
    }

    [HttpPost("properties")]
    public async Task<IActionResult> CreateApplicationPropertyAsync([FromBody] CreateApplicationPropertyRequest request)
    {
        var data = await _appService.CreateApplicationPropertyAsync(request);
        var response = ApiResponse<ApplicationPropertyResponse>.Created(data);
        return CreatedAtAction("GetApplicationPropertyById", new { id = data.Id }, response);
    }

    [HttpPost("update/properties/{id:guid}")]
    public async Task<IActionResult> UpdateApplicationPropertyAsync(Guid id, [FromBody] UpdateApplicationPropertyRequest request)
    {
        await _appService.UpdateApplicationPropertyAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Uygulama özelliği başarıyla güncellendi."));
    }

    [HttpPost("delete/properties/{id:guid}")]
    public async Task<IActionResult> DeleteApplicationPropertyAsync(Guid id)
    {
        await _appService.DeleteApplicationPropertyAsync(id);
        return Ok(ApiResponse<object>.NoContent("Uygulama özelliği başarıyla silindi."));
    }
}
