using Application.DTOs.SocialMedia;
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
    public async Task<IActionResult> GetAllAccountsAsync()
    {
        var data = await _socialMediaService.GetAllAccountsAsync();
        return Ok(ApiResponse<List<SocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("accounts/{id:guid}")]
    public async Task<IActionResult> GetAccountByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetAccountByIdAsync(id);
        return Ok(ApiResponse<SocialMediaAccountResponse>.Success(data));
    }

    [HttpGet("accounts/by-user/{userId:guid}")]
    public async Task<IActionResult> GetAccountsByUserIdAsync(Guid userId)
    {
        var data = await _socialMediaService.GetAccountsByUserIdAsync(userId);
        return Ok(ApiResponse<List<SocialMediaAccountResponse>>.Success(data));
    }

    [HttpPost("accounts")]
    public async Task<IActionResult> CreateAccountAsync([FromBody] CreateSocialMediaAccountRequest request)
    {
        var data = await _socialMediaService.CreateAccountAsync(request);
        var response = ApiResponse<SocialMediaAccountResponse>.Created(data);
        return CreatedAtAction(nameof(GetAccountByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("accounts/update/{id:guid}")]
    public async Task<IActionResult> UpdateAccountAsync(Guid id, [FromBody] UpdateSocialMediaAccountRequest request)
    {
        await _socialMediaService.UpdateAccountAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Sosyal medya hesabı başarıyla güncellendi."));
    }

    [HttpPost("accounts/delete/{id:guid}")]
    public async Task<IActionResult> DeleteAccountAsync(Guid id)
    {
        await _socialMediaService.DeleteAccountAsync(id);
        return Ok(ApiResponse<object>.NoContent("Sosyal medya hesabı başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  USER SOCIAL MEDIA ACCOUNT PROPERTY
    // ══════════════════════════════════════

    [HttpGet("properties")]
    public async Task<IActionResult> GetAllPropertiesAsync()
    {
        var data = await _socialMediaService.GetAllPropertiesAsync();
        return Ok(ApiResponse<List<SocialMediaAccountPropertyResponse>>.Success(data));
    }

    [HttpGet("properties/{id:guid}")]
    public async Task<IActionResult> GetPropertyByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetPropertyByIdAsync(id);
        return Ok(ApiResponse<SocialMediaAccountPropertyResponse>.Success(data));
    }

    [HttpGet("accounts/{accountId:guid}/properties")]
    public async Task<IActionResult> GetPropertiesByAccountIdAsync(Guid accountId)
    {
        var data = await _socialMediaService.GetPropertiesByAccountIdAsync(accountId);
        return Ok(ApiResponse<List<SocialMediaAccountPropertyResponse>>.Success(data));
    }

    [HttpPost("properties")]
    public async Task<IActionResult> CreatePropertyAsync([FromBody] CreateSocialMediaAccountPropertyRequest request)
    {
        var data = await _socialMediaService.CreatePropertyAsync(request);
        var response = ApiResponse<SocialMediaAccountPropertyResponse>.Created(data);
        return CreatedAtAction(nameof(GetPropertyByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("properties/update/{id:guid}")]
    public async Task<IActionResult> UpdatePropertyAsync(Guid id, [FromBody] UpdateSocialMediaAccountPropertyRequest request)
    {
        await _socialMediaService.UpdatePropertyAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Özellik başarıyla güncellendi."));
    }

    [HttpPost("properties/delete/{id:guid}")]
    public async Task<IActionResult> DeletePropertyAsync(Guid id)
    {
        await _socialMediaService.DeletePropertyAsync(id);
        return Ok(ApiResponse<object>.NoContent("Özellik başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  USER SOCIAL MEDIA ACCOUNT
    // ══════════════════════════════════════

    [HttpGet("user-accounts")]
    public async Task<IActionResult> GetAllUserAccountsAsync()
    {
        var data = await _socialMediaService.GetAllUserAccountsAsync();
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("user-accounts/{id:guid}")]
    public async Task<IActionResult> GetUserAccountByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetUserAccountByIdAsync(id);
        return Ok(ApiResponse<UserSocialMediaAccountResponse>.Success(data));
    }

    [HttpGet("user-accounts/by-user/{userId:guid}")]
    public async Task<IActionResult> GetUserAccountsByUserIdAsync(Guid userId)
    {
        var data = await _socialMediaService.GetUserAccountsByUserIdAsync(userId);
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    [HttpGet("user-accounts/by-account/{accountId:guid}")]
    public async Task<IActionResult> GetUserAccountsByAccountIdAsync(Guid accountId)
    {
        var data = await _socialMediaService.GetUserAccountsByAccountIdAsync(accountId);
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    [HttpPost("user-accounts")]
    public async Task<IActionResult> CreateUserAccountAsync([FromBody] CreateUserSocialMediaAccountRequest request)
    {
        var data = await _socialMediaService.CreateUserAccountAsync(request);
        var response = ApiResponse<UserSocialMediaAccountResponse>.Created(data);
        return CreatedAtAction(nameof(GetUserAccountByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("user-accounts/update/{id:guid}")]
    public async Task<IActionResult> UpdateUserAccountAsync(Guid id, [FromBody] UpdateUserSocialMediaAccountRequest request)
    {
        await _socialMediaService.UpdateUserAccountAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("User social media account başarıyla güncellendi."));
    }

    [HttpPost("user-accounts/delete/{id:guid}")]
    public async Task<IActionResult> DeleteUserAccountAsync(Guid id)
    {
        await _socialMediaService.DeleteUserAccountAsync(id);
        return Ok(ApiResponse<object>.NoContent("User social media account başarıyla silindi."));
    }
}
