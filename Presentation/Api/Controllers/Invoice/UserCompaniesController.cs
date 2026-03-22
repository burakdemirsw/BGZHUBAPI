using Application.DTOs.UserCompany;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class UserCompaniesController : ControllerBase
{
    private readonly IUserCompanyService _userCompanyService;

    public UserCompaniesController(IUserCompanyService userCompanyService)
    {
        _userCompanyService = userCompanyService;
    }

    /// <summary>
    /// Tüm şirketleri getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<UserCompanyResponse>>>> GetAllAsync()
    {
        var data = await _userCompanyService.GetAllAsync();
        return Ok(ApiResponse<List<UserCompanyResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre şirket getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserCompanyResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _userCompanyService.GetByIdAsync(id);
        return Ok(ApiResponse<UserCompanyResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait şirketleri getirir.
    /// </summary>
    [HttpGet("user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserCompanyResponse>>>> GetByUserIdAsync(Guid userId)
    {
        var data = await _userCompanyService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<UserCompanyResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni şirket oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserCompanyResponse>>> CreateAsync([FromBody] CreateUserCompanyRequest request)
    {
        var data = await _userCompanyService.CreateAsync(request);
        var response = ApiResponse<UserCompanyResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut şirketi günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateUserCompanyRequest request)
    {
        await _userCompanyService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Şirket başarıyla güncellendi."));
    }

    /// <summary>
    /// Şirketi siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _userCompanyService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Şirket başarıyla silindi."));
    }
}
