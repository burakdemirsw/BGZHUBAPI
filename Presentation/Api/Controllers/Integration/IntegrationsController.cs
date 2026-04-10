using Application.DTOs.Integration;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class IntegrationsController : ControllerBase
{
    private readonly IIntegrationService _integrationService;

    public IntegrationsController(IIntegrationService integrationService)
    {
        _integrationService = integrationService;
    }

    // ══════════════════════════════════════
    //  INTEGRATION
    // ══════════════════════════════════════

    /// <summary>
    /// Tüm integration'ları getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<IntegrationResponse>>>> GetAllAsync()
    {
        var data = await _integrationService.GetAllIntegrationsAsync();
        return Ok(ApiResponse<List<IntegrationResponse>>.Success(data));
    }

    /// <summary>
    /// Integration'ları sayfalanmış ve detaylı (IntegrationType bilgileri dahil) getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<IntegrationDetailResponse>>>> GetPagedAsync([FromBody] PaginationRequest request)
    {
        var data = await _integrationService.GetIntegrationsPagedAsync(request);
        return Ok(ApiResponse<PagedResult<IntegrationDetailResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre integration getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<IntegrationResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _integrationService.GetIntegrationByIdAsync(id);
        return Ok(ApiResponse<IntegrationResponse>.Success(data));
    }

    /// <summary>
    /// Yeni integration oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<IntegrationResponse>>> CreateAsync([FromBody] CreateIntegrationRequest request)
    {
        var data = await _integrationService.CreateIntegrationAsync(request);
        var response = ApiResponse<IntegrationResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Integration günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateIntegrationRequest request)
    {
        await _integrationService.UpdateIntegrationAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Integration başarıyla güncellendi."));
    }

    /// <summary>
    /// Integration siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _integrationService.DeleteIntegrationAsync(id);
        return Ok(ApiResponse<object>.NoContent("Integration başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  INTEGRATION USER
    // ══════════════════════════════════════

    /// <summary>
    /// Tüm integration user'ları getirir.
    /// </summary>
    //[HttpGet("users")]
    //public async Task<ActionResult<ApiResponse<List<IntegrationUserResponse>>>> GetAllUsersAsync()
    //{
    //    var data = await _integrationService.GetAllIntegrationUsersAsync();
    //    return Ok(ApiResponse<List<IntegrationUserResponse>>.Success(data));
    //}

    /// <summary>
    /// Integration user'ları sayfalanmış ve detaylı (kullanıcı ve integration bilgileri dahil) getirir.
    /// </summary>
    [HttpPost("users/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<IntegrationUserDetailResponse>>>> GetUsersPagedAsync([FromBody] PaginationRequest request)
    {
        var data = await _integrationService.GetIntegrationUsersPagedAsync(request);
        return Ok(ApiResponse<PagedResult<IntegrationUserDetailResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre integration user getirir.
    /// </summary>
    [HttpGet("users/{id:guid}")]
    public async Task<ActionResult<ApiResponse<IntegrationUserResponse>>> GetUserByIdAsync(Guid id)
    {
        var data = await _integrationService.GetIntegrationUserByIdAsync(id);
        return Ok(ApiResponse<IntegrationUserResponse>.Success(data));
    }

    /// <summary>
    /// Integration'a göre user'ları getirir.
    /// </summary>
    [HttpGet("{integrationId:guid}/users")]
    public async Task<ActionResult<ApiResponse<List<IntegrationUserResponse>>>> GetUsersByIntegrationIdAsync(Guid integrationId)
    {
        var data = await _integrationService.GetIntegrationUsersByIntegrationIdAsync(integrationId);
        return Ok(ApiResponse<List<IntegrationUserResponse>>.Success(data));
    }

    /// <summary>
    /// User'a göre integration user'ları getirir.
    /// </summary>
    [HttpGet("users/by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationUserResponse>>>> GetUsersByUserIdAsync(Guid userId)
    {
        var data = await _integrationService.GetIntegrationUsersByUserIdAsync(userId);
        return Ok(ApiResponse<List<IntegrationUserResponse>>.Success(data));
    }

    /// <summary>
    /// Company'ye göre integration user'ları özet bilgilerle getirir.
    /// </summary>
    [HttpGet("users/by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<IntegrationUserSummaryResponse>>>> GetUsersByCompanyIdAsync(Guid companyId)
    {
        var data = await _integrationService.GetIntegrationUsersByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<IntegrationUserSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni integration user oluşturur.
    /// </summary>
    [HttpPost("users")]
    public async Task<ActionResult<ApiResponse<IntegrationUserResponse>>> CreateUserAsync([FromBody] CreateIntegrationUserRequest request)
    {
        var data = await _integrationService.CreateIntegrationUserAsync(request);
        var response = ApiResponse<IntegrationUserResponse>.Created(data);
        return CreatedAtAction("GetUserById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Integration user günceller.
    /// </summary>
    [HttpPost("update/users/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateUserAsync(Guid id, [FromBody] UpdateIntegrationUserRequest request)
    {
        await _integrationService.UpdateIntegrationUserAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Integration user başarıyla güncellendi."));
    }

    /// <summary>
    /// Integration user siler.
    /// </summary>
    [HttpPost("delete/users/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteUserAsync(Guid id)
    {
        await _integrationService.DeleteIntegrationUserAsync(id);
        return Ok(ApiResponse<object>.NoContent("Integration user başarıyla silindi."));
    }

    /// <summary>
    /// IntegrationUser ve ilişkili IntegrationProperties ile UserIntegrationUserSocialMediaAccounts kayıtlarını toplu siler.
    /// </summary>
    [HttpPost("users/delete-with-relations")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteUserWithRelationsAsync([FromBody] DeleteIntegrationUserWithRelationsRequest request)
    {
        await _integrationService.DeleteIntegrationUserWithRelationsAsync(request);
        return Ok(ApiResponse<object>.NoContent("Integration user ve ilişkili tüm kayıtlar başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  INTEGRATION PROPERTY
    // ══════════════════════════════════════

    /// <summary>
    /// Integration property'leri sayfalanmış olarak getirir (companyId üzerinden filtreli).
    /// </summary>
    [HttpPost("properties/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<IntegrationPropertyResponse>>>> GetAllPropertiesAsync([FromBody] PaginationRequest request)
    {
        var data = await _integrationService.GetIntegrationPropertiesPagedAsync(request);
        return Ok(ApiResponse<PagedResult<IntegrationPropertyResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre integration property getirir.
    /// </summary>
    [HttpGet("properties/{id:guid}")]
    public async Task<ActionResult<ApiResponse<IntegrationPropertyResponse>>> GetPropertyByIdAsync(Guid id)
    {
        var data = await _integrationService.GetIntegrationPropertyByIdAsync(id);
        return Ok(ApiResponse<IntegrationPropertyResponse>.Success(data));
    }

    /// <summary>
    /// IntegrationUser'a göre property'leri sayfalanmış olarak getirir (companyId üzerinden filtreli).
    /// </summary>
    [HttpPost("properties/by-integration-user/{integrationUserId:guid}")]
    public async Task<ActionResult<ApiResponse<PagedResult<IntegrationPropertyResponse>>>> GetPropertiesByIntegrationUserIdAsync(Guid integrationUserId, [FromBody] PaginationRequest request)
    {
        var data = await _integrationService.GetIntegrationPropertiesByIntegrationUserPagedAsync(integrationUserId, request);
        return Ok(ApiResponse<PagedResult<IntegrationPropertyResponse>>.Success(data));
    }

    ///// <summary>
    ///// User'a göre integration property'leri getirir.
    ///// </summary>
    //[HttpGet("properties/by-user/{userId:guid}")]
    //public async Task<ActionResult<ApiResponse<List<IntegrationPropertyResponse>>>> GetPropertiesByUserIdAsync(Guid userId)
    //{
    //    var data = await _integrationService.GetIntegrationPropertiesByUserIdAsync(userId);
    //    return Ok(ApiResponse<List<IntegrationPropertyResponse>>.Success(data));
    //}

    ///// <summary>
    ///// Company'ye göre integration property'leri getirir.
    ///// </summary>
    //[HttpGet("properties/by-company/{companyId:guid}")]
    //public async Task<ActionResult<ApiResponse<List<IntegrationPropertyResponse>>>> GetPropertiesByCompanyIdAsync(Guid companyId)
    //{
    //    var data = await _integrationService.GetIntegrationPropertiesByCompanyIdAsync(companyId);
    //    return Ok(ApiResponse<List<IntegrationPropertyResponse>>.Success(data));
    //}

    /// <summary>
    /// Yeni integration property oluşturur.
    /// </summary>
    [HttpPost("properties")]
    public async Task<ActionResult<ApiResponse<IntegrationPropertyResponse>>> CreatePropertyAsync([FromBody] CreateIntegrationPropertyRequest request)
    {
        var data = await _integrationService.CreateIntegrationPropertyAsync(request);
        var response = ApiResponse<IntegrationPropertyResponse>.Created(data);
        return CreatedAtAction("GetPropertyById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Integration property günceller.
    /// </summary>
    [HttpPost("update/properties/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdatePropertyAsync(Guid id, [FromBody] UpdateIntegrationPropertyRequest request)
    {
        await _integrationService.UpdateIntegrationPropertyAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Integration property başarıyla güncellendi."));
    }

    /// <summary>
    /// Integration property siler.
    /// </summary>
    [HttpPost("delete/properties/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeletePropertyAsync(Guid id)
    {
        await _integrationService.DeleteIntegrationPropertyAsync(id);
        return Ok(ApiResponse<object>.NoContent("Integration property başarıyla silindi."));
    }

    /// <summary>
    /// Ticimax bağlantı ayarlarını günceller (XmlUrl, WebServisKodu, Site, kargoId).
    /// Çalışma şekli: IntegrationUserId ve IntegrationId ile eşleşen IntegrationConnection ve IntegrationProperties güncellenir veya oluşturulur.
    /// </summary>
    [HttpPost("update-ticimax")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateTicimaxAsync([FromBody] UpdateTicimaxRequest request)
    {
        try
        {
            await _integrationService.UpdateTicimaxAsync(request);
            return Ok(ApiResponse<object>.NoContent("Ticimax bağlantı bilgileri başarıyla güncellendi."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, 400));
        }
    }

    /// <summary>
    /// CompanyId vererek o company'e ait IntegrationUsers ve IntegrationProperties ile birlikte
    /// mevcut Integration'ları getirir.
    /// - Integrations: tüm integration listesi
    /// - IntegrationUsers: companyId'ye ait integration user özetleri
    /// - IntegrationProperties: companyId'ye ait property listesi
    /// </summary>
    [HttpGet("company/{companyId:guid}/all")]
    public async Task<ActionResult<ApiResponse<CompanyIntegrationsResponse>>> GetCompanyIntegrationsAsync(Guid companyId)
    {
        try
        {
            var integrations = await _integrationService.GetAllIntegrationsAsync();
            var integrationUsers = await _integrationService.GetIntegrationUsersByCompanyIdAsync(companyId);
            var integrationProperties = await _integrationService.GetIntegrationPropertiesByCompanyIdAsync(companyId);

            var response = new CompanyIntegrationsResponse(
                Integrations: integrations,
                IntegrationUsers: integrationUsers,
                IntegrationProperties: integrationProperties);

            return Ok(ApiResponse<CompanyIntegrationsResponse>.Success(response, null));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<CompanyIntegrationsResponse>.Fail(ex.Message, 400));
        }
    }
}

/// <summary>
/// Company'e bağlı integration özet verisi.
/// </summary>
public record CompanyIntegrationsResponse(
    List<Application.DTOs.Integration.IntegrationResponse> Integrations,
    List<Application.DTOs.Integration.IntegrationUserSummaryResponse> IntegrationUsers,
    List<Application.DTOs.Integration.IntegrationPropertyResponse> IntegrationProperties);
