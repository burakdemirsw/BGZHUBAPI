using Application.DTOs.SocialMedia;
using Api.Models;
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
        return CreatedAtAction("GetAccountById", new { id = data.Id }, response);
    }

    [HttpPost("update/accounts/{id:guid}")]
    public async Task<IActionResult> UpdateAccountAsync(Guid id, [FromBody] UpdateSocialMediaAccountRequest request)
    {
        await _socialMediaService.UpdateAccountAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Sosyal medya hesabı başarıyla güncellendi."));
    }

    [HttpPost("delete/accounts/{id:guid}")]
    public async Task<IActionResult> DeleteAccountAsync(Guid id)
    {
        await _socialMediaService.DeleteAccountAsync(id);
        return Ok(ApiResponse<object>.NoContent("Sosyal medya hesabı başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  SOCIAL MEDIA ACCOUNT DESCRIPTION
    // ══════════════════════════════════════

    [HttpGet("descriptions")]
    public async Task<IActionResult> GetAllDescriptionsAsync()
    {
        var data = await _socialMediaService.GetAllDescriptionsAsync();
        return Ok(ApiResponse<List<SocialMediaAccountDescriptionResponse>>.Success(data));
    }

    [HttpGet("descriptions/{id:guid}")]
    public async Task<IActionResult> GetDescriptionByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetDescriptionByIdAsync(id);
        return Ok(ApiResponse<SocialMediaAccountDescriptionResponse>.Success(data));
    }

    [HttpGet("accounts/{accountId:guid}/descriptions")]
    public async Task<IActionResult> GetDescriptionsByAccountIdAsync(Guid accountId)
    {
        var data = await _socialMediaService.GetDescriptionsByAccountIdAsync(accountId);
        return Ok(ApiResponse<List<SocialMediaAccountDescriptionResponse>>.Success(data));
    }

    [HttpPost("descriptions")]
    public async Task<IActionResult> CreateDescriptionAsync([FromBody] CreateSocialMediaAccountDescriptionRequest request)
    {
        var data = await _socialMediaService.CreateDescriptionAsync(request);
        var response = ApiResponse<SocialMediaAccountDescriptionResponse>.Created(data);
        return CreatedAtAction("GetDescriptionById", new { id = data.Id }, response);
    }

    [HttpPost("update/descriptions/{id:guid}")]
    public async Task<IActionResult> UpdateDescriptionAsync(Guid id, [FromBody] UpdateSocialMediaAccountDescriptionRequest request)
    {
        await _socialMediaService.UpdateDescriptionAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Açıklama başarıyla güncellendi."));
    }

    [HttpPost("delete/descriptions/{id:guid}")]
    public async Task<IActionResult> DeleteDescriptionAsync(Guid id)
    {
        await _socialMediaService.DeleteDescriptionAsync(id);
        return Ok(ApiResponse<object>.NoContent("Açıklama başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  SOCIAL MEDIA ACCOUNT PROPERTY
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
        return CreatedAtAction("GetPropertyById", new { id = data.Id }, response);
    }

    [HttpPost("update/properties/{id:guid}")]
    public async Task<IActionResult> UpdatePropertyAsync(Guid id, [FromBody] UpdateSocialMediaAccountPropertyRequest request)
    {
        await _socialMediaService.UpdatePropertyAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Özellik başarıyla güncellendi."));
    }

    [HttpPost("delete/properties/{id:guid}")]
    public async Task<IActionResult> DeletePropertyAsync(Guid id)
    {
        await _socialMediaService.DeletePropertyAsync(id);
        return Ok(ApiResponse<object>.NoContent("Özellik başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  USER SOCIAL MEDIA ACCOUNT
    // ══════════════════════════════════════

    /// <summary>
    /// Tüm user social media account'ları getirir.
    /// </summary>
    [HttpGet("user-accounts")]
    public async Task<IActionResult> GetAllUserAccountsAsync()
    {
        var data = await _socialMediaService.GetAllUserAccountsAsync();
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre user social media account getirir.
    /// </summary>
    [HttpGet("user-accounts/{id:guid}")]
    public async Task<IActionResult> GetUserAccountByIdAsync(Guid id)
    {
        var data = await _socialMediaService.GetUserAccountByIdAsync(id);
        return Ok(ApiResponse<UserSocialMediaAccountResponse>.Success(data));
    }

    /// <summary>
    /// User'a göre social media account'ları getirir.
    /// </summary>
    [HttpGet("user-accounts/by-user/{userId:guid}")]
    public async Task<IActionResult> GetUserAccountsByUserIdAsync(Guid userId)
    {
        var data = await _socialMediaService.GetUserAccountsByUserIdAsync(userId);
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// Social media account'a göre user'ları getirir.
    /// </summary>
    [HttpGet("user-accounts/by-account/{accountId:guid}")]
    public async Task<IActionResult> GetUserAccountsByAccountIdAsync(Guid accountId)
    {
        var data = await _socialMediaService.GetUserAccountsByAccountIdAsync(accountId);
        return Ok(ApiResponse<List<UserSocialMediaAccountResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni user social media account oluşturur.
    /// </summary>
    [HttpPost("user-accounts")]
    public async Task<IActionResult> CreateUserAccountAsync([FromBody] CreateUserSocialMediaAccountRequest request)
    {
        var data = await _socialMediaService.CreateUserAccountAsync(request);
        var response = ApiResponse<UserSocialMediaAccountResponse>.Created(data);
        return CreatedAtAction("GetUserAccountById", new { id = data.Id }, response);
    }

    /// <summary>
    /// User social media account günceller.
    /// </summary>
    [HttpPost("update/user-accounts/{id:guid}")]
    public async Task<IActionResult> UpdateUserAccountAsync(Guid id, [FromBody] UpdateUserSocialMediaAccountRequest request)
    {
        await _socialMediaService.UpdateUserAccountAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("User social media account başarıyla güncellendi."));
    }

    /// <summary>
    /// User social media account siler.
    /// </summary>
    [HttpPost("delete/user-accounts/{id:guid}")]
    public async Task<IActionResult> DeleteUserAccountAsync(Guid id)
    {
        await _socialMediaService.DeleteUserAccountAsync(id);
        return Ok(ApiResponse<object>.NoContent("User social media account başarıyla silindi."));
    }
}
