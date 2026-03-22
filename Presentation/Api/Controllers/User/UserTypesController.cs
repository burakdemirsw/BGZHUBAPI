using Application.DTOs.UserType;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Kullanıcı tipi yönetimi (Admin, Manager, Agent, Viewer)
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class UserTypesController : ControllerBase
{
    private readonly IUserTypeService _service;

    public UserTypesController(IUserTypeService service)
    {
        _service = service;
    }

    /// <summary>
    /// Kullanıcı tiplerini sayfalanmış olarak getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<UserTypeResponse>>>> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<UserTypeResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre kullanıcı tipi getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserTypeResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<UserTypeResponse>.Success(data));
    }

    /// <summary>
    /// Koda göre kullanıcı tipi getirir.
    /// </summary>
    [HttpGet("by-code/{code}")]
    public async Task<ActionResult<ApiResponse<UserTypeResponse>>> GetByCodeAsync(string code)
    {
        var data = await _service.GetByCodeAsync(code);
        return Ok(ApiResponse<UserTypeResponse>.Success(data));
    }

    /// <summary>
    /// Yeni kullanıcı tipi oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserTypeResponse>>> CreateAsync([FromBody] CreateUserTypeRequest request)
    {
        var data = await _service.CreateAsync(request);
        var response = ApiResponse<UserTypeResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    /// <summary>
    /// Kullanıcı tipini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateUserTypeRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Kullanıcı tipi başarıyla güncellendi."));
    }

    /// <summary>
    /// Kullanıcı tipini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Kullanıcı tipi başarıyla silindi."));
    }
}
