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

    [HttpPost("accounts/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<SocialMediaAccountResponse>>>> GetAccountsPaged([FromBody] PaginationRequest request)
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
        return Ok(ApiResponse<SocialMediaAccountResponse>.Created(data));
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

    [HttpPost("properties/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<SocialMediaAccountPropertyResponse>>>> GetPropertiesPaged([FromBody] PaginationRequest request)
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
        return Ok(ApiResponse<SocialMediaAccountPropertyResponse>.Created(data));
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

    [HttpPost("user-accounts/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<UserSocialMediaAccountResponse>>>> GetUserAccountsPaged([FromBody] PaginationRequest request)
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
        return Ok(ApiResponse<UserSocialMediaAccountResponse>.Created(data));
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

    /// <summary>
    /// UserSocialMediaAccount ve ilişkili Properties ile IntegrationUserSocialMediaAccounts kayıtlarını toplu siler.
    /// </summary>
    [HttpPost("user-accounts/delete-with-relations")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteUserAccountWithRelationsAsync([FromBody] DeleteUserSocialMediaAccountWithRelationsRequest request)
    {
        await _socialMediaService.DeleteUserAccountWithRelationsAsync(request);
        return Ok(ApiResponse<object>.NoContent("User social media account ve ilişkili tüm kayıtlar başarıyla silindi."));
    }

    /// <summary>
    /// CompanyId vererek o company'e ait SocialMediaAccounts, UserSocialMediaAccounts
    /// ve UserSocialMediaAccountProperties verilerini getirir.
    /// </summary>
    [HttpGet("company/{companyId:guid}/all")]
    public async Task<ActionResult<ApiResponse<CompanySocialMediaResponse>>> GetCompanySocialMediaAsync(Guid companyId)
    {
        var accounts = await _socialMediaService.GetAccountsByCompanyIdAsync(companyId);
        var userAccounts = await _socialMediaService.GetUserAccountsByCompanyIdAsync(companyId);
        var properties = await _socialMediaService.GetPropertiesByCompanyIdAsync(companyId);

        var response = new CompanySocialMediaResponse(
            Accounts: accounts,
            UserAccounts: userAccounts,
            Properties: properties);

        return Ok(ApiResponse<CompanySocialMediaResponse>.Success(response, null));
    }
}

/// <summary>
/// Company'e bağlı sosyal medya özet verisi.
/// </summary>
public record CompanySocialMediaResponse(
    List<SocialMediaAccountResponse> Accounts,
    List<UserSocialMediaAccountResponse> UserAccounts,
    List<SocialMediaAccountPropertyResponse> Properties);
