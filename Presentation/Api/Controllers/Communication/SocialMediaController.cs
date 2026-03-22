using Application.DTOs.SocialMedia;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class SocialMediaController : ControllerBase
{
    private readonly ISocialMediaService _socialMediaService;

    public SocialMediaController(ISocialMediaService socialMediaService)
    {
        _socialMediaService = socialMediaService;
    }

    // ══════════════════════════════════════
    //  SOCIAL MEDIA ACCOUNT
    // ══════════════════════════════════════

    [HttpGet("accounts")]
    public async Task<ActionResult<ApiResponse<PagedResult<SocialMediaAccountResponse>>>> GetAccountsPaged([FromQuery] PaginationRequest request)
    {
        var data = await _socialMediaService.GetAccountsPagedAsync(request);
        return Ok(ApiResponse<PagedResult<SocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("accounts/{id:guid}")]
    public async Task<ActionResult<ApiResponse<SocialMediaAccountResponse>>> GetAccountByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetAccountByIdAsync(id);
        return Ok(ApiResponse<SocialMediaAccountResponse>.Success(data));
    }

    [HttpGet("accounts/by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<SocialMediaAccountResponse>>>> GetAccountsByUserIdAsync(Guid userId)
    {
        var data = await _socialMediaService.GetAccountsByUserIdAsync(userId);
        return Ok(ApiResponse<List<SocialMediaAccountResponse>>.Success(data));
    }

    [HttpPost("accounts")]
    public async Task<ActionResult<ApiResponse<SocialMediaAccountResponse>>> CreateAccountAsync([FromBody] CreateSocialMediaAccountRequest request)
    {
        var data = await _socialMediaService.CreateAccountAsync(request);
        var response = ApiResponse<SocialMediaAccountResponse>.Created(data);
        return CreatedAtAction(nameof(GetAccountByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("accounts/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAccountAsync(Guid id, [FromBody] UpdateSocialMediaAccountRequest request)
    {
        await _socialMediaService.UpdateAccountAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Sosyal medya hesabı başarıyla güncellendi."));
    }

    [HttpPost("accounts/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAccountAsync(Guid id)
    {
        await _socialMediaService.DeleteAccountAsync(id);
        return Ok(ApiResponse<object>.NoContent("Sosyal medya hesabı başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  USER SOCIAL MEDIA ACCOUNT PROPERTY
    // ══════════════════════════════════════

    [HttpGet("properties")]
    public async Task<ActionResult<ApiResponse<PagedResult<SocialMediaAccountPropertyResponse>>>> GetPropertiesPaged([FromQuery] PaginationRequest request)
    {
        var data = await _socialMediaService.GetPropertiesPagedAsync(request);
        return Ok(ApiResponse<PagedResult<SocialMediaAccountPropertyResponse>>.Success(data));
    }

    [HttpGet("properties/{id:guid}")]
    public async Task<ActionResult<ApiResponse<SocialMediaAccountPropertyResponse>>> GetPropertyByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetPropertyByIdAsync(id);
        return Ok(ApiResponse<SocialMediaAccountPropertyResponse>.Success(data));
    }

    [HttpGet("accounts/{accountId:guid}/properties")]
    public async Task<ActionResult<ApiResponse<List<SocialMediaAccountPropertyResponse>>>> GetPropertiesByAccountIdAsync(Guid accountId)
    {
        var data = await _socialMediaService.GetPropertiesByAccountIdAsync(accountId);
        return Ok(ApiResponse<List<SocialMediaAccountPropertyResponse>>.Success(data));
    }

    [HttpPost("properties")]
    public async Task<ActionResult<ApiResponse<SocialMediaAccountPropertyResponse>>> CreatePropertyAsync([FromBody] CreateSocialMediaAccountPropertyRequest request)
    {
        var data = await _socialMediaService.CreatePropertyAsync(request);
        var response = ApiResponse<SocialMediaAccountPropertyResponse>.Created(data);
        return CreatedAtAction(nameof(GetPropertyByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("properties/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdatePropertyAsync(Guid id, [FromBody] UpdateSocialMediaAccountPropertyRequest request)
    {
        await _socialMediaService.UpdatePropertyAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Özellik başarıyla güncellendi."));
    }

    [HttpPost("properties/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeletePropertyAsync(Guid id)
    {
        await _socialMediaService.DeletePropertyAsync(id);
        return Ok(ApiResponse<object>.NoContent("Özellik başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  USER SOCIAL MEDIA ACCOUNT
    // ══════════════════════════════════════

    [HttpGet("user-accounts")]
    public async Task<ActionResult<ApiResponse<PagedResult<UserSocialMediaAccountResponse>>>> GetUserAccountsPaged([FromQuery] PaginationRequest request)
    {
        var data = await _socialMediaService.GetUserAccountsPagedAsync(request);
        return Ok(ApiResponse<PagedResult<UserSocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("user-accounts/{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserSocialMediaAccountResponse>>> GetUserAccountByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetUserAccountByIdAsync(id);
        return Ok(ApiResponse<UserSocialMediaAccountResponse>.Success(data));
    }

    [HttpGet("user-accounts/by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserSocialMediaAccountResponse>>>> GetUserAccountsByUserIdAsync(Guid userId)
    {
        var data = await _socialMediaService.GetUserAccountsByUserIdAsync(userId);
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("user-accounts/by-account/{accountId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserSocialMediaAccountResponse>>>> GetUserAccountsByAccountIdAsync(Guid accountId)
    {
        var data = await _socialMediaService.GetUserAccountsByAccountIdAsync(accountId);
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    [HttpPost("user-accounts")]
    public async Task<ActionResult<ApiResponse<UserSocialMediaAccountResponse>>> CreateUserAccountAsync([FromBody] CreateUserSocialMediaAccountRequest request)
    {
        var data = await _socialMediaService.CreateUserAccountAsync(request);
        var response = ApiResponse<UserSocialMediaAccountResponse>.Created(data);
        return CreatedAtAction(nameof(GetUserAccountByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("user-accounts/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateUserAccountAsync(Guid id, [FromBody] UpdateUserSocialMediaAccountRequest request)
    {
        await _socialMediaService.UpdateUserAccountAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("User social media account başarıyla güncellendi."));
    }

    [HttpPost("user-accounts/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteUserAccountAsync(Guid id)
    {
        await _socialMediaService.DeleteUserAccountAsync(id);
        return Ok(ApiResponse<object>.NoContent("User social media account başarıyla silindi."));
    }
}
