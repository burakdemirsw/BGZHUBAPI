using Application.DTOs.TeamUser;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class TeamUsersController : ControllerBase
{
    private readonly ITeamUserService _teamUserService;

    public TeamUsersController(ITeamUserService teamUserService)
    {
        _teamUserService = teamUserService;
    }

    /// <summary>
    /// Tüm takım kullanıcılarını sayfalı getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<TeamUserResponse>>>> GetPagedAsync([FromBody] PaginationRequest request)
    {
        var data = await _teamUserService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<TeamUserResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre takım kullanıcısı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<TeamUserResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _teamUserService.GetByIdAsync(id);
        return Ok(ApiResponse<TeamUserResponse>.Success(data));
    }

    /// <summary>
    /// Takıma ait kullanıcıları getirir.
    /// </summary>
    [HttpGet("by-team/{teamId:guid}")]
    public async Task<ActionResult<ApiResponse<List<TeamUserResponse>>>> GetByTeamIdAsync(Guid teamId)
    {
        var data = await _teamUserService.GetByTeamIdAsync(teamId);
        return Ok(ApiResponse<List<TeamUserResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait takımları getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<TeamUserResponse>>>> GetByUserIdAsync(Guid userId)
    {
        var data = await _teamUserService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<TeamUserResponse>>.Success(data));
    }

    /// <summary>
    /// Takıma yeni kullanıcı ekler.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<TeamUserResponse>>> CreateAsync([FromBody] CreateTeamUserRequest request)
    {
        var data = await _teamUserService.CreateAsync(request);
        var response = ApiResponse<TeamUserResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Takım kullanıcısını günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateTeamUserRequest request)
    {
        await _teamUserService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Takım kullanıcısı başarıyla güncellendi."));
    }

    /// <summary>
    /// Takım kullanıcısını siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _teamUserService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Takım kullanıcısı başarıyla silindi."));
    }
}
