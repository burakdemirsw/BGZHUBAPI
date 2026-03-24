using Application.DTOs.UserIntegrationUserSocialMediaAccount;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class UserIntegrationUserSocialMediaAccountsController : ControllerBase
{
    private readonly IUserIntegrationUserSocialMediaAccountService _service;

    public UserIntegrationUserSocialMediaAccountsController(IUserIntegrationUserSocialMediaAccountService service)
    {
        _service = service;
    }

    /// <summary>
    /// Kayıtları sayfalanmış olarak getirir. companyId sorgu parametresi zorunludur.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UserIntegrationUserSocialMediaAccountResponse>>>> GetPaged([FromQuery] Guid companyId, [FromQuery] PaginationRequest request)
    {
        if (companyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<PagedResult<UserIntegrationUserSocialMediaAccountResponse>>.Fail("companyId zorunludur.", 400));
        }

        var data = await _service.GetByCompanyIdAsync(companyId, request);
        return Ok(ApiResponse<PagedResult<UserIntegrationUserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre kayıt getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserIntegrationUserSocialMediaAccountResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<UserIntegrationUserSocialMediaAccountResponse>.Success(data));
    }

    /// <summary>
    /// IntegrationUser Id'sine göre kayıtları getirir.
    /// </summary>
    [HttpGet("by-integration-user/{integrationUserId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserIntegrationUserSocialMediaAccountResponse>>>> GetByIntegrationUserIdAsync(Guid integrationUserId)
    {
        var data = await _service.GetByIntegrationUserIdAsync(integrationUserId);
        return Ok(ApiResponse<List<UserIntegrationUserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// UserSocialMediaAccount Id'sine göre kayıtları getirir.
    /// </summary>
    [HttpGet("by-social-media-account/{userSocialMediaAccountId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserIntegrationUserSocialMediaAccountResponse>>>> GetByUserSocialMediaAccountIdAsync(Guid userSocialMediaAccountId)
    {
        var data = await _service.GetByUserSocialMediaAccountIdAsync(userSocialMediaAccountId);
        return Ok(ApiResponse<List<UserIntegrationUserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcı Id'sine göre kayıtları getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserIntegrationUserSocialMediaAccountResponse>>>> GetByUserIdAsync(Guid userId)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<UserIntegrationUserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// Şirket Id'sine göre kayıtları getirir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<PagedResult<UserIntegrationUserSocialMediaAccountResponse>>>> GetByCompanyIdAsync(Guid companyId, [FromQuery] PaginationRequest request)
    {
        var data = await _service.GetByCompanyIdAsync(companyId, request);
        return Ok(ApiResponse<PagedResult<UserIntegrationUserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni kayıt oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserIntegrationUserSocialMediaAccountResponse>>> CreateAsync([FromBody] CreateUserIntegrationUserSocialMediaAccountRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<UserIntegrationUserSocialMediaAccountResponse>.Created(data));
    }

    /// <summary>
    /// Mevcut kaydı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateUserIntegrationUserSocialMediaAccountRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kayıt başarıyla güncellendi."));
    }

    /// <summary>
    /// Kaydı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Kayıt başarıyla silindi."));
    }
}
