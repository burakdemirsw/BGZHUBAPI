using System.Security.Claims;
using Application.DTOs.UserRequest;
using Application.DTOs.UserRequestMessage;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Repositories;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class UserRequestsController : ControllerBase
{
    private readonly IUserRequestService _userRequestService;
    private readonly IRoleUserRepository _roleUserRepository;

    public UserRequestsController(IUserRequestService userRequestService, IRoleUserRepository roleUserRepository)
    {
        _userRequestService = userRequestService;
        _roleUserRepository = roleUserRepository;
    }

    /// <summary>
    /// Talepleri sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<UserRequestResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

        var data = await _userRequestService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<UserRequestResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre talep getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserRequestResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _userRequestService.GetByIdAsync(id);
        return Ok(ApiResponse<UserRequestResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait tüm talepleri getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserRequestResponse>>>> GetByUserIdAsync(Guid userId)
    {
        var data = await _userRequestService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<UserRequestResponse>>.Success(data));
    }

    /// <summary>
    /// Atanmış kullanıcıya ait tüm talepleri getirir.
    /// </summary>
    [HttpGet("by-assigned-user/{assignedUserId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserRequestResponse>>>> GetByAssignedUserIdAsync(Guid assignedUserId)
    {
        var data = await _userRequestService.GetByAssignedUserIdAsync(assignedUserId);
        return Ok(ApiResponse<List<UserRequestResponse>>.Success(data));
    }

    /// <summary>
    /// Duruma göre talepleri getirir.
    /// </summary>
    [HttpGet("by-status/{statusId:guid}")]
    public async Task<ActionResult<ApiResponse<List<UserRequestResponse>>>> GetByStatusIdAsync(Guid statusId)
    {
        var data = await _userRequestService.GetByStatusIdAsync(statusId);
        return Ok(ApiResponse<List<UserRequestResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni talep oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserRequestResponse>>> CreateAsync([FromBody] CreateUserRequestRequest request)
    {
        var data = await _userRequestService.CreateAsync(request);
        var response = ApiResponse<UserRequestResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut talebi günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateUserRequestRequest request)
    {
        await _userRequestService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Talep başarıyla güncellendi."));
    }

    /// <summary>
    /// Talebi kapatır.
    /// </summary>
    [HttpPost("close/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> CloseRequestAsync(Guid id)
    {
        await _userRequestService.CloseRequestAsync(id);
        return Ok(ApiResponse<object>.NoContent("Talep başarıyla kapatıldı."));
    }

    /// <summary>
    /// Talebi siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _userRequestService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Talep başarıyla silindi."));
    }

    // ══════════════════════════════════════════════════════════════════════
    // Admin İşlemleri
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tüm şirketlerin taleplerini sayfalanmış olarak getirir. Sadece Admin rolüne sahip kullanıcılar erişebilir.
    /// </summary>
    [HttpPost("admin-paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<UserRequestResponse>>>> GetAllPaged([FromBody] AdminPaginationRequest request)
    {
        if (!await IsCurrentUserAdminAsync())
            return StatusCode(403, ApiResponse<object>.Fail("Bu işlemi yapmak için Admin rolü gereklidir.", 403));

        var data = await _userRequestService.GetAllPagedAsync(request);
        return Ok(ApiResponse<PagedResult<UserRequestResponse>>.Success(data));
    }

    // ══════════════════════════════════════════════════════════════════════
    // UserRequestMessage İşlemleri
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Talebe ait tüm mesajları getirir.
    /// </summary>
    [HttpGet("{requestId:guid}/messages")]
    public async Task<ActionResult<ApiResponse<List<UserRequestMessageResponse>>>> GetMessagesByRequestIdAsync(Guid requestId)
    {
        var data = await _userRequestService.GetMessagesByRequestIdAsync(requestId);
        return Ok(ApiResponse<List<UserRequestMessageResponse>>.Success(data));
    }

    /// <summary>
    /// Talebe yeni mesaj ekler.
    /// </summary>
    [HttpPost("messages")]
    public async Task<ActionResult<ApiResponse<UserRequestMessageResponse>>> AddMessageAsync([FromBody] CreateUserRequestMessageRequest request)
    {
        var data = await _userRequestService.AddMessageAsync(request);
        return Ok(ApiResponse<UserRequestMessageResponse>.Created(data));
    }

    // ══════════════════════════════════════════════════════════════════════
    // Private Helpers
    // ══════════════════════════════════════════════════════════════════════

    private Guid GetUserIdFromClaims()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.FindFirst("userId")?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
            throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

        return userId;
    }

    private async Task<bool> IsCurrentUserAdminAsync()
    {
        var userId = GetUserIdFromClaims();

        return await _roleUserRepository
            .GetWhere(ru => ru.UserId == userId, tracking: false)
            .Include(ru => ru.Role)
            .AnyAsync(ru => ru.Role.RoleDescription.ToLower() == "admin");
    }
}
