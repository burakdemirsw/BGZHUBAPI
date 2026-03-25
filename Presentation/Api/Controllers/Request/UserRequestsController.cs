using Application.DTOs.UserRequest;
using Application.DTOs.UserRequestMessage;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class UserRequestsController : ControllerBase
{
    private readonly IUserRequestService _userRequestService;

    public UserRequestsController(IUserRequestService userRequestService)
    {
        _userRequestService = userRequestService;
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
}
