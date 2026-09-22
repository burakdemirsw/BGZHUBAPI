using Api.Common.Models;
using Application.DTOs.Apps;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AppsController : ControllerBase
{
    private readonly IAppService _appService;

    public AppsController(IAppService appService)
    {
        _appService = appService;
    }

    // ══════════════════════════════════════════════════════════════
    // Applications
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Tüm uygulamaları getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<AppResponse>>>> GetAllAsync()
    {
        var data = await _appService.GetAllAsync();
        return Ok(ApiResponse<List<AppResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre uygulama getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AppResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _appService.GetByIdAsync(id);
        return Ok(ApiResponse<AppResponse>.Success(data));
    }

    /// <summary>
    /// Yeni uygulama oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<AppResponse>>> CreateAsync([FromBody] CreateAppRequest request)
    {
        var data = await _appService.CreateAsync(request);
        var response = ApiResponse<AppResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Uygulamayı günceller (kod değişmez).
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAppRequest request)
    {
        await _appService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent(""));
    }

    /// <summary>
    /// Kullanıcısı olmayan uygulamayı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _appService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent(""));
    }

    // ══════════════════════════════════════════════════════════════
    // ApplicationUsers
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Uygulamaya bağlı kullanıcıları getirir.
    /// </summary>
    [HttpGet("{applicationId:guid}/users")]
    public async Task<ActionResult<ApiResponse<List<AppUserResponse>>>> GetUsersByApplicationIdAsync(Guid applicationId)
    {
        var data = await _appService.GetUsersByApplicationIdAsync(applicationId);
        return Ok(ApiResponse<List<AppUserResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcının bağlı olduğu uygulamaları getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AppUserResponse>>>> GetApplicationsByUserIdAsync(Guid userId)
    {
        var data = await _appService.GetApplicationsByUserIdAsync(userId);
        return Ok(ApiResponse<List<AppUserResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre uygulama-kullanıcı bağını getirir.
    /// </summary>
    [HttpGet("users/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AppUserResponse>>> GetAppUserByIdAsync(Guid id)
    {
        var data = await _appService.GetAppUserByIdAsync(id);
        return Ok(ApiResponse<AppUserResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıyı uygulamaya bağlar.
    /// </summary>
    [HttpPost("users")]
    public async Task<ActionResult<ApiResponse<AppUserResponse>>> CreateAppUserAsync([FromBody] CreateAppUserRequest request)
    {
        var data = await _appService.CreateAppUserAsync(request);
        var response = ApiResponse<AppUserResponse>.Created(data);
        return CreatedAtAction("GetAppUserById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Uygulama-kullanıcı bağının aktifliğini günceller.
    /// </summary>
    [HttpPost("users/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAppUserAsync(Guid id, [FromBody] UpdateAppUserRequest request)
    {
        await _appService.UpdateAppUserAsync(id, request);
        return Ok(ApiResponse<object>.NoContent(""));
    }

    /// <summary>
    /// Uygulama-kullanıcı bağını siler.
    /// </summary>
    [HttpPost("users/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAppUserAsync(Guid id)
    {
        await _appService.DeleteAppUserAsync(id);
        return Ok(ApiResponse<object>.NoContent(""));
    }
}
